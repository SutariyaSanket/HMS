using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

// The caller resolves the patient from the authenticated principal. No patient
// identifiers, queue entries or clinical text are returned by this read model.
public sealed class PatientVisitService(IMongoDatabase db, SlotService slots, TimeProvider clock, EarlierSlotService offers)
{
    public async Task<object> ReadAsync(string patientId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (start, end) = slots.GetUtcDayRange(slots.GetClinicDate(now));
        var appointments = db.GetCollection<Appointment>(CollectionNames.Appointments);
        var visits = await appointments.Find(x => x.PatientId == patientId &&
            (x.StartTime >= start || x.Status == AppointmentStatuses.InConsultation ||
                x.Status == AppointmentStatuses.CheckedIn || x.NeedsReschedule))
            .SortBy(x => x.StartTime).ToListAsync();
        var available = new Dictionary<string, EarlierOffer>();
        foreach (var visit in visits.Where(x => x.EarlierRequestedAt != null && EarlierSlotService.Eligible(x, now)))
        {
            if (await offers.FindAsync(visit) is { } offer) available[visit.Id] = offer;
        }
        var doctorIds = visits.Select(x => x.DoctorId).Distinct().ToArray();
        var doctors = await db.GetCollection<Doctor>(CollectionNames.Doctors)
            .Find(x => doctorIds.Contains(x.Id)).ToListAsync();
        var departmentIds = doctors.Select(x => x.DepartmentId).Distinct().ToArray();
        var departments = await db.GetCollection<Department>(CollectionNames.Departments)
            .Find(x => departmentIds.Contains(x.Id)).ToListAsync();
        var visitIds = visits.Select(x => x.Id).ToArray();
        var bills = await db.GetCollection<Invoice>(CollectionNames.Invoices)
            .Find(x => x.PatientId == patientId && visitIds.Contains(x.AppointmentId!))
            .Project(x => new { x.AppointmentId, x.Status }).ToListAsync();
        var reports = await db.GetCollection<Investigation>("investigations")
            .Find(x => x.PatientId == patientId && visitIds.Contains(x.AppointmentId))
            .Project(x => new { x.AppointmentId, x.ReleasedAt }).ToListAsync();

        var waitingFor = visits.Where(x => x.Status == AppointmentStatuses.CheckedIn && !x.NeedsReschedule)
            .Select(x => x.DoctorId).Distinct().ToArray();
        var ahead = new Dictionary<string, int>();
        if (waitingFor.Length > 0)
        {
            var queue = await appointments.Find(x => waitingFor.Contains(x.DoctorId)
                    && x.StartTime >= start && x.StartTime < end &&
                    (x.Status == AppointmentStatuses.CheckedIn || x.Status == AppointmentStatuses.InConsultation))
                .Project(x => new Appointment { Id = x.Id, DoctorId = x.DoctorId, TokenNumber = x.TokenNumber,
                    Status = x.Status, StartTime = x.StartTime, NeedsReschedule = x.NeedsReschedule }).ToListAsync();
            foreach (var clinic in queue.GroupBy(x => x.DoctorId))
            {
                var position = clinic.Count(x => x.Status == AppointmentStatuses.InConsultation);
                foreach (var waiting in AppointmentService.WaitingOrder(clinic)) ahead[waiting.Id] = position++;
            }
        }

        return new
        {
            asOf = now,
            items = visits.Select(visit =>
            {
                var doctor = doctors.Find(x => x.Id == visit.DoctorId);
                var department = departments.Find(x => x.Id == doctor?.DepartmentId);
                var signed = visit.Consultation?.SignedAt != null;
                var today = visit.StartTime >= start && visit.StartTime < end;
                return new
                {
                    earlierEligible = EarlierSlotService.Eligible(visit, now) && doctor?.IsActive == true && department?.IsActive == true,
                    watching = visit.EarlierRequestedAt != null,
                    offer = available.GetValueOrDefault(visit.Id),
                    visit.Id, visit.StartTime, visit.EndTime, visit.Status, visit.NeedsReschedule,
                    visit.TokenNumber, today, doctor = doctor?.FullName, department = department?.Name,
                    room = doctor?.Room, floor = department?.Floor,
                    peopleAhead = ahead.TryGetValue(visit.Id, out var count) ? count : (int?)null,
                    pastTime = visit.StartTime < now && visit.Status == AppointmentStatuses.Scheduled,
                    signed, summaryVersion = signed ? visit.Consultation!.Version : 0, followUp = signed ? visit.Consultation?.FollowUpDate : null,
                    prescription = signed && visit.Consultation!.Items.Count > 0 && !visit.PublicationPending,
                    pendingReports = reports.Count(x => x.AppointmentId == visit.Id && x.ReleasedAt == null),
                    releasedReports = reports.Count(x => x.AppointmentId == visit.Id && x.ReleasedAt != null),
                    bill = bills.Find(x => x.AppointmentId == visit.Id)?.Status
                };
            }).ToList()
        };
    }
}
