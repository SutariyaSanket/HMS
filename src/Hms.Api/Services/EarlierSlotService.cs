using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public sealed record EarlierPreference(bool Enabled);
public sealed record AcceptEarlierRequest([Required, StringLength(32, MinimumLength = 32)] string Key);
public sealed record EarlierOffer(string Key, DateTime StartTime, DateTime ExpiresAt, [property: JsonIgnore] int Revision);

// The cancellation itself publishes an expiring opportunity. It is never a hold.
// A patient sees only the time and a random key, never the cancelled visit's ID.
public sealed class EarlierSlotService(IMongoDatabase db, IAppointmentRepository repository,
    AppointmentService appointments, DoctorService doctors, SlotService slots, TimeProvider clock)
{
    private const int LifetimeMinutes = 15;

    public static bool Eligible(Appointment visit, DateTime now) =>
        visit.Status == AppointmentStatuses.Scheduled && !visit.NeedsReschedule &&
        visit.Type is AppointmentTypes.Online or AppointmentTypes.Phone or AppointmentTypes.FollowUp &&
        visit.StartTime > now.AddMinutes(30);

    public static void Release(Appointment visit, DateTime now)
    {
        if (Eligible(visit, now))
        {
            visit.ReleasedSlotAt = now;
            visit.ReleasedSlotKey = Guid.NewGuid().ToString("N");
        }
        visit.EarlierRequestedAt = null;
    }

    private async Task<Appointment> OwnAsync(CurrentUser current, string id)
    {
        if (current.Role != Roles.Patient) throw ApiException.Forbidden("Patient account required.");
        await appointments.GetByIdAsync(current, id);
        return await repository.FindByIdAsync(id) ?? throw ApiException.NotFound("Appointment not found.");
    }

    public async Task SetAsync(CurrentUser current, string id, bool enabled)
    {
        var visit = await OwnAsync(current, id);
        var now = clock.GetUtcNow().UtcDateTime;
        if (enabled && !Eligible(visit, now)) throw ApiException.Conflict("This visit is no longer eligible.");
        if (enabled == visit.EarlierRequestedAt.HasValue) return;
        visit.EarlierRequestedAt = enabled ? now : null;
        await repository.UpdateAsync(visit);
    }

    public async Task<EarlierOffer?> FindAsync(Appointment visit, string? key = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (!Eligible(visit, now) || visit.EarlierRequestedAt is not { } since) return null;
        var cutoff = now.AddMinutes(-LifetimeMinutes);
        var from = now.AddMinutes(30);
        var collection = db.GetCollection<Appointment>(CollectionNames.Appointments);
        var filter = Builders<Appointment>.Filter.Where(x => x.DoctorId == visit.DoctorId &&
            x.Type == visit.Type && x.PatientId != visit.PatientId && x.Status == AppointmentStatuses.Cancelled &&
            x.StartTime > from && x.StartTime < visit.StartTime && x.ReleasedSlotAt >= since &&
            x.ReleasedSlotAt > cutoff && x.ReleasedSlotKey != null);
        if (key != null) filter &= Builders<Appointment>.Filter.Eq(x => x.ReleasedSlotKey, key);
        var options = await collection.Find(filter).SortBy(x => x.StartTime)
            .Project(x => new { x.StartTime, x.EndTime, x.ReleasedSlotAt, x.ReleasedSlotKey }).ToListAsync();
        foreach (var option in options)
        {
            if (visit.FollowUpOfId != null && await repository.FindByIdAsync(visit.FollowUpOfId) is { } original &&
                original.StartTime >= option.StartTime) continue;
            var day = slots.GetClinicDate(option.StartTime);
            var (start, end) = slots.GetUtcDayRange(day);
            var other = await repository.GetByPatientAndRangeAsync(visit.PatientId, start, end);
            if (other.Any(x => x.Id != visit.Id && x.Status is not (AppointmentStatuses.Cancelled or AppointmentStatuses.Rescheduled)
                && (x.DoctorId == visit.DoctorId || (x.StartTime < option.EndTime && x.EndTime > option.StartTime)))) continue;
            var times = await doctors.GetSlotsAsync(visit.DoctorId, day.ToString("yyyy-MM-dd"), visit.Id);
            if (times.Any(x => x.Status == "Available" && x.StartTime == option.StartTime && x.EndTime == option.EndTime))
                return new EarlierOffer(option.ReleasedSlotKey!, option.StartTime,
                    option.ReleasedSlotAt!.Value.AddMinutes(LifetimeMinutes), visit.Revision);
        }
        return null;
    }

    public async Task<AppointmentDto> AcceptAsync(CurrentUser current, string id, string key)
    {
        var visit = await OwnAsync(current, id);
        if (visit.AcceptedSlotKey == key) return await appointments.GetByIdAsync(current, id);
        var offer = await FindAsync(visit, key)
            ?? throw ApiException.Conflict("This offer is no longer available. Check your current appointment.");
        // The existing availability lease protects the capacity checks. The
        // revision and active-time unique index protect the single replacement.
        return await appointments.RescheduleAsync(current, id,
            new RescheduleAppointmentRequest { StartTime = offer.StartTime }, offer);
    }
}
