using System.Text.RegularExpressions;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public sealed class EmergencyService(IMongoDatabase db, IPatientRepository patients,
    IAppointmentRepository appointments, AppointmentService booking, TimeProvider clock)
{
    private readonly IMongoCollection<EmergencyRequest> requests =
        db.GetCollection<EmergencyRequest>(CollectionNames.EmergencyRequests);
    private readonly IMongoCollection<Appointment> visits =
        db.GetCollection<Appointment>(CollectionNames.Appointments);

    private static bool Staff(CurrentUser actor) => actor.Role is Roles.Receptionist or Roles.Admin;

    private async Task<string?> PatientScope(CurrentUser actor)
    {
        if (string.IsNullOrEmpty(actor.UserId)) throw ApiException.Unauthorized("Sign in again.");
        if (Staff(actor)) return null;
        if (actor.Role != Roles.Patient) throw ApiException.Forbidden("Access denied.");
        return (await patients.FindByUserIdAsync(actor.UserId))?.Id
            ?? throw ApiException.Forbidden("A linked patient record is required.");
    }

    private async Task<string> CheckedPatient(string? id)
    {
        if (!ObjectId.TryParse(id, out _) || await patients.FindByIdAsync(id!) is not { } patient)
            throw ApiException.Validation("Select a registered patient.");
        return patient.Id;
    }

    public async Task<List<EmergencyDto>> ListAsync(CurrentUser actor)
    {
        var patientId = await PatientScope(actor);
        var scope = patientId == null ? Builders<EmergencyRequest>.Filter.Empty :
            Builders<EmergencyRequest>.Filter.Eq(x => x.PatientId, patientId);
        // Always retain outstanding requests, regardless of the number of recent arrivals.
        var pending = await requests.Find(scope & Builders<EmergencyRequest>.Filter.Eq(x => x.AppointmentId, null))
            .SortByDescending(x => x.CreatedAt).ToListAsync();
        var recent = await requests.Find(scope & Builders<EmergencyRequest>.Filter.Ne(x => x.AppointmentId, null))
            .SortByDescending(x => x.UpdatedAt).Limit(20).ToListAsync();
        // An arrival can be confirmed between these two reads. Prefer the linked result.
        var linkedIds = recent.Select(x => x.Id).ToHashSet();
        pending.RemoveAll(x => linkedIds.Contains(x.Id));
        pending.AddRange(recent);
        return await Describe(pending, Staff(actor));
    }

    public async Task<EmergencyDto> SubmitAsync(CurrentUser actor, EmergencySubmission input)
    {
        var patientId = await PatientScope(actor);
        var staff = Staff(actor);
        if (!staff && (input.PatientId != null || input.HandedOff || input.Source is not (null or "Portal")))
            throw ApiException.Forbidden("Patients can only submit their own requests.");
        if (staff && input.Source is not ("WalkIn" or "Phone"))
            throw ApiException.Validation("Choose walk-in or phone.");
        if (staff && input.PatientId != null) patientId = await CheckedPatient(input.PatientId);
        var callback = Regex.Replace(input.Callback ?? "", @"[\s()-]", "");
        if ((callback.Length > 0 || input.Source != "WalkIn") &&
            !Regex.IsMatch(callback, @"^(?:\+?91|0)?[0-9]{10}$"))
            throw ApiException.Validation("Confirm a 10-digit callback number.");
        if (input.RequestKey == Guid.Empty) throw ApiException.Validation("A request key is required.");

        // Use MongoDB's millisecond precision so retries return the same submission time.
        var now = DateTimeOffset.FromUnixTimeMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds()).UtcDateTime;
        var item = new EmergencyRequest
        {
            CreatedAt = now,
            CreatedBy = actor.UserId!, RequestKey = input.RequestKey.ToString("N"),
            Source = input.Source ?? "Portal", PatientId = patientId,
            Callback = callback, Reason = input.Reason?.Trim() ?? ""
        };
        item.Record("Submitted", actor.UserId!, now);
        if (input.HandedOff) item.Record("HandedOff", actor.UserId!, now);
        try
        {
            await requests.InsertOneAsync(item);
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            var prior = await requests.Find(x => x.CreatedBy == actor.UserId && x.RequestKey == item.RequestKey)
                .FirstOrDefaultAsync();
            if (prior == null || prior.Source != item.Source || prior.Callback != callback ||
                prior.Reason != item.Reason || (patientId != null && prior.PatientId != patientId))
                throw ApiException.Conflict("This request key was already used. Refresh to check the original.");
            item = prior;
        }
        return (await Describe([item], staff)).Single();
    }

    // WorkflowWriteFilter shares the availability lease with ordinary walk-ins.
    public async Task<EmergencyDto> UpdateAsync(CurrentUser actor, string id, EmergencyUpdate input)
    {
        if (!Staff(actor) || actor.UserId == null) throw ApiException.Forbidden("Reception access required.");
        if (!ObjectId.TryParse(id, out _)) throw ApiException.NotFound("Request not found.");
        var item = await requests.Find(x => x.Id == id).FirstOrDefaultAsync()
            ?? throw ApiException.NotFound("Request not found.");
        var count = item.History.Count;
        var now = clock.GetUtcNow().UtcDateTime;
        switch (input.Action)
        {
            case "Attach":
                var patientId = await CheckedPatient(input.PatientId);
                if (item.PatientId != null && item.PatientId != patientId)
                    throw ApiException.Conflict("A patient is already linked.");
                item.PatientId = patientId;
                break;
            case "Arrived":
                if (item.PatientId == null || !ObjectId.TryParse(input.DoctorId, out _))
                    throw ApiException.Validation("Select a registered patient and emergency doctor.");
                item.AppointmentId = await ConfirmArrival(actor, item, input.DoctorId!);
                break;
            case "Acknowledged":
            case "Contacted":
            case "HandedOff":
                break;
            default:
                throw ApiException.Validation("Unknown reception action.");
        }
        if (!item.Has(input.Action))
        {
            item.Record(input.Action, actor.UserId, now);
            var result = await requests.ReplaceOneAsync(x => x.Id == id && x.History.Count == count, item);
            if (result.MatchedCount != 1) throw ApiException.Conflict("Request changed. Refresh and retry.");
        }
        return (await Describe([item], true)).Single();
    }

    private async Task<string> ConfirmArrival(CurrentUser actor, EmergencyRequest item, string doctorId)
    {
        // Recover a completed insert even if the process stopped before writing the history.
        var existing = await appointments.FindByIdAsync(item.AppointmentId ?? item.Id);
        if (existing == null && item.AppointmentId == null)
            existing = await visits.Find(x => x.PatientId == item.PatientId && x.Type == AppointmentTypes.Emergency &&
                (x.Status == AppointmentStatuses.CheckedIn || x.Status == AppointmentStatuses.InConsultation))
                .FirstOrDefaultAsync();
        if (existing != null)
        {
            if (existing.PatientId != item.PatientId || existing.Type != AppointmentTypes.Emergency ||
                existing.DoctorId != doctorId)
                throw ApiException.Conflict("An emergency arrival already exists. Check the assigned doctor.");
            return existing.Id;
        }
        if (item.AppointmentId != null) throw ApiException.Conflict("Check the original visit with reception.");
        var created = await booking.CreateWalkInAsync(actor, new WalkInAppointmentRequest
        {
            PatientId = item.PatientId, DoctorId = doctorId, Reason = "Emergency arrival"
        }, item.Id);
        return created.Id;
    }

    private async Task<List<EmergencyDto>> Describe(List<EmergencyRequest> items, bool staff)
    {
        if (items.Count == 0) return [];
        var names = new Dictionary<string, (string Name, string Uhid)>();
        if (staff)
        {
            var ids = items.Select(x => x.PatientId).OfType<string>().Distinct().ToArray();
            var people = await db.GetCollection<Patient>(CollectionNames.Patients)
                .Find(x => ids.Contains(x.Id)).Project(x => new { x.Id, x.FullName, x.UHID }).ToListAsync();
            foreach (var person in people) names[person.Id] = (person.FullName, person.UHID);
        }
        var visitIds = items.Select(x => x.AppointmentId).OfType<string>().ToArray();
        var linked = await visits.Find(x => visitIds.Contains(x.Id))
            .Project(x => new { x.Id, x.PatientId, x.StartTime, x.Status, x.TokenNumber }).ToListAsync();
        var arrivals = linked.ToDictionary(x => (x.Id, x.PatientId));
        return items.Select(item =>
        {
            names.TryGetValue(item.PatientId ?? "", out var patient);
            arrivals.TryGetValue((item.AppointmentId ?? "", item.PatientId ?? ""), out var visit);
            var handoff = item.Has("HandedOff");
            var contacted = item.Has("Contacted");
            var acknowledged = item.Has("Acknowledged") || contacted || handoff || item.AppointmentId != null;
            var status = visit != null ? "Arrived" : handoff ? "HandedOff" : contacted ? "Contacted" :
                acknowledged ? "Acknowledged" : "Submitted";
            return new EmergencyDto(item.Id, "EM-" + item.Id.ToUpperInvariant(), item.CreatedAt,
                item.Source, status, acknowledged, contacted, handoff, patient.Name, patient.Uhid,
                staff ? item.Callback : null, staff ? item.Reason : null,
                visit == null ? null : new EmergencyArrival(visit.Id, visit.StartTime, visit.Status, visit.TokenNumber));
        }).ToList();
    }
}
