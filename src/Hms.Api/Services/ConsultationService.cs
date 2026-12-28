using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public sealed class ConsultationService(IMongoDatabase database, IAppointmentRepository appointments,
    IDoctorRepository doctors, IPatientRepository patients, IMedicalRecordRepository records,
    VisitBilling billing, TimeProvider clock, SlotService slots)
{
    private IMongoCollection<Investigation> Reports => database.GetCollection<Investigation>("investigations");

    private async Task<Appointment> VisitAsync(CurrentUser user, string id, bool allowPatient = false)
    {
        var visit = await appointments.FindByIdAsync(id) ?? throw ApiException.NotFound("Visit not found.");
        if (user.Role == Roles.Doctor && (await doctors.FindByUserIdAsync(user.UserId!))?.Id == visit.DoctorId)
            return visit;
        if (allowPatient && user.Role == Roles.Patient && (await patients.FindByUserIdAsync(user.UserId!))?.Id == visit.PatientId)
            return visit;
        throw ApiException.Forbidden("You cannot access this visit.");
    }

    // The public projection deliberately has no internal notes field.
    private static object View(Appointment visit, bool summary = false)
    {
        var c = visit.Consultation ?? new Consultation();
        var status = c.SignedAt.HasValue ? "Signed" : "Draft";
        if (summary)
            return new { appointmentId = visit.Id, c.Version, status, c.ChiefComplaint, c.Findings, c.Diagnosis,
                c.Advice, c.FollowUpDate, c.Items, c.Investigations, c.SignedAt, c.SignedBy, c.Amendments };
        return new { appointmentId = visit.Id, c.Version, status, c.ChiefComplaint, c.Findings, c.Diagnosis,
            c.Notes, c.Advice, c.FollowUpDate, c.Items, c.Investigations, c.SignedAt, c.SignedBy, c.Amendments };
    }

    public async Task<object> ReadAsync(CurrentUser user, string id, bool summary)
    {
        var visit = await VisitAsync(user, id, summary);
        if (summary && visit.Consultation?.SignedAt == null)
            throw ApiException.NotFound("No released summary for this visit.");
        return View(visit, summary);
    }

    private static void RequireVersion(Appointment visit, int version)
    {
        if ((visit.Consultation?.Version ?? 0) != version)
            throw ApiException.Conflict("This version is out of date. Reopen the consultation before saving.");
    }

    public async Task<object> SaveAsync(CurrentUser user, string id, ConsultationRequest input)
    {
        var visit = await VisitAsync(user, id);
        RequireVersion(visit, input.Version);
        if (visit.Status != AppointmentStatuses.InConsultation || visit.Consultation?.SignedAt != null ||
            await records.ExistsByAppointmentIdAsync(id))
            throw ApiException.Conflict("Start an unsigned visit before saving a draft.");
        if (input.Investigations.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 150)
            || input.Items.Any(x => x == null))
            throw ApiException.Validation("Check each investigation and prescription item.");
        visit.Consultation = new Consultation
        {
            Version = input.Version + 1,
            ChiefComplaint = input.ChiefComplaint.Trim(), Findings = input.Findings.Trim(),
            Diagnosis = input.Diagnosis.Trim(), Notes = input.Notes.Trim(), Advice = input.Advice.Trim(),
            FollowUpDate = input.FollowUpDate is { } f ? DateTime.SpecifyKind(f.Date, DateTimeKind.Utc) : null,
            Items = input.Items.Select(MedicalRecordService.ToPrescriptionItem).ToList(),
            Investigations = input.Investigations.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };
        await appointments.UpdateAsync(visit);
        return View(visit);
    }

    public async Task<object> SignAsync(CurrentUser user, string id, int version)
    {
        var visit = await VisitAsync(user, id);
        var c = visit.Consultation ?? throw ApiException.Conflict("Save a draft before signing.");
        if (c.SignedAt == null)
        {
            RequireVersion(visit, version);
            if (visit.Status != AppointmentStatuses.InConsultation)
                throw ApiException.Conflict("The consultation is not active.");
            var now = DateTime.UnixEpoch.AddMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds());
            if (string.IsNullOrWhiteSpace(c.ChiefComplaint) || string.IsNullOrWhiteSpace(c.Diagnosis)
                || string.IsNullOrWhiteSpace(c.Advice))
                throw ApiException.Validation("Complaint, diagnosis and advice are required to sign.");
            if (c.Items.Any(x => string.IsNullOrWhiteSpace(x.Dosage) || string.IsNullOrWhiteSpace(x.Frequency)))
                throw ApiException.Validation("Provide dosage and frequency for each prescribed medicine.");
            if (c.FollowUpDate is { } date && DateOnly.FromDateTime(date) <= slots.GetClinicDate(now))
                throw ApiException.Validation("Select a future follow-up date.");

            c.Version++;
            c.SignedBy = user.UserId;
            c.SignedAt = visit.CompletedAt = now;
            visit.StatusChangedBy = user.UserId;
            visit.Status = AppointmentStatuses.Completed;
            visit.PublicationPending = true;
            try { await appointments.UpdateAsync(visit); }
            catch (ApiException e) when (e.StatusCode == 409)
            {
                visit = await VisitAsync(user, id);
                if (visit.Consultation?.SignedAt == null) throw;
            }
        }
        if (visit.PublicationPending) await PublishAsync(visit);
        return View(visit);
    }

    public async Task<object> AmendAsync(CurrentUser user, string id, AmendmentRequest input)
    {
        var visit = await VisitAsync(user, id);
        RequireVersion(visit, input.Version);
        if (visit.Consultation?.SignedAt == null) throw ApiException.Conflict("Sign before adding an amendment.");
        visit.Consultation.Amendments.Add(new Amendment(input.Text.Trim(), user.UserId!, clock.GetUtcNow().UtcDateTime));
        visit.Consultation.Version++;
        await appointments.UpdateAsync(visit);
        return View(visit);
    }

    // Standalone MongoDB has no cross-collection transaction. The signed visit
    // is authoritative. Every projection can be safely replayed after interruption.
    private async Task PublishAsync(Appointment visit)
    {
        var c = visit.Consultation!;
        var record = new MedicalRecord
        {
            Id = visit.Id, PatientId = visit.PatientId, DoctorId = visit.DoctorId, AppointmentId = visit.Id,
            ChiefComplaint = c.ChiefComplaint, Diagnosis = c.Diagnosis, Symptoms = c.Findings,
            Advice = c.Advice, FollowUpDate = c.FollowUpDate, VisitDate = c.SignedAt!.Value
        };
        await database.GetCollection<MedicalRecord>(CollectionNames.MedicalRecords).UpdateOneAsync(
            x => x.Id == visit.Id, new BsonDocument("$setOnInsert", record.ToBsonDocument()), new UpdateOptions { IsUpsert = true });
        if (c.Items.Count > 0)
        {
            var prescription = new Prescription
            {
                Id = visit.Id, MedicalRecordId = record.Id, PatientId = visit.PatientId, DoctorId = visit.DoctorId, Items = c.Items
            };
            await database.GetCollection<Prescription>(CollectionNames.Prescriptions).UpdateOneAsync(
                x => x.Id == visit.Id, new BsonDocument("$setOnInsert", prescription.ToBsonDocument()), new UpdateOptions { IsUpsert = true });
        }
        foreach (var name in c.Investigations)
        {
            var test = new Investigation { AppointmentId = visit.Id, PatientId = visit.PatientId, Name = name };
            await Reports.UpdateOneAsync(x => x.AppointmentId == visit.Id && x.Name == name,
                new BsonDocument("$setOnInsert", test.ToBsonDocument()), new UpdateOptions { IsUpsert = true });
        }
        await billing.EnsureAsync(visit);
        await database.GetCollection<Appointment>(CollectionNames.Appointments).UpdateOneAsync(
            x => x.Id == visit.Id && x.PublicationPending,
            Builders<Appointment>.Update.Unset(x => x.PublicationPending).Inc(x => x.Revision, 1));
    }

    public async Task RecoverAsync()
    {
        var pending = await database.GetCollection<Appointment>(CollectionNames.Appointments)
            .Find(x => x.PublicationPending).ToListAsync();
        foreach (var visit in pending) await PublishAsync(visit);
    }

    private static object Report(Investigation test) => new
    {
        test.Id, test.AppointmentId, test.Name, test.CreatedAt, status = test.ReleasedAt.HasValue ? "Released" : "Pending",
        test.Result, test.ReleasedAt
    };

    public async Task<IEnumerable<object>> ListReportsAsync(CurrentUser user, string id)
    {
        if (!ObjectId.TryParse(id, out _)) throw ApiException.NotFound("Patient not found.");
        if (user.Role == Roles.Patient && (await patients.FindByUserIdAsync(user.UserId!))?.Id != id)
            throw ApiException.Forbidden("Only your reports are available.");
        if (user.Role == Roles.Doctor)
        {
            var doctor = await doctors.FindByUserIdAsync(user.UserId!);
            if (doctor == null || !await appointments.HasScheduledOrCompletedAppointmentAsync(doctor.Id, id))
                throw ApiException.Forbidden("No care relationship.");
        }
        var releasedOnly = user.Role == Roles.Patient;
        var tests = await Reports.Find(x => x.PatientId == id && (!releasedOnly || x.ReleasedAt != null))
            .SortByDescending(x => x.CreatedAt).ToListAsync();
        return tests.Select(Report);
    }

    // Lab staff need a worklist without access to the general patient directory.
    public async Task<PagedResult<object>> PendingAsync(int page, int pageSize)
    {
        var pending = Builders<Investigation>.Filter.Eq(x => x.ReleasedAt, null);
        var orders = await Reports.Find(pending).SortBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync();
        var ids = orders.Select(x => x.PatientId).Distinct().ToList();
        var identities = await database.GetCollection<Patient>(CollectionNames.Patients)
            .Find(Builders<Patient>.Filter.In(x => x.Id, ids)).Project(x => new { x.Id, x.UHID }).ToListAsync();
        var uhids = identities.ToDictionary(x => x.Id, x => x.UHID);
        return new PagedResult<object>
        {
            Total = await Reports.CountDocumentsAsync(pending), Page = page, PageSize = pageSize,
            Items = orders.Select(x => (object)new
            {
                x.Id, x.PatientId, uhid = uhids.GetValueOrDefault(x.PatientId),
                x.AppointmentId, x.Name, x.CreatedAt, status = "Pending"
            }).ToList()
        };
    }

    public async Task<object> ReleaseAsync(CurrentUser user, string id, string result)
    {
        if (!ObjectId.TryParse(id, out _)) throw ApiException.NotFound("Report not found.");
        var now = DateTime.UnixEpoch.AddMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds());
        var test = await Reports.FindOneAndUpdateAsync(x => x.Id == id && x.ReleasedAt == null,
            Builders<Investigation>.Update.Set(x => x.Result, result.Trim()).Set(x => x.ReleasedBy, user.UserId)
                .Set(x => x.ReleasedAt, now).Set(x => x.UpdatedAt, now),
            new FindOneAndUpdateOptions<Investigation> { ReturnDocument = ReturnDocument.After });
        if (test == null) throw ApiException.Conflict("No pending investigation with this reference.");
        return Report(test);
    }
}
