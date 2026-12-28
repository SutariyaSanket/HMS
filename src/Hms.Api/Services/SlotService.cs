using System.Globalization;
using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Microsoft.Extensions.Options;

namespace Hms.Api.Services;

public class SlotService
{
    private readonly IAppointmentRepository _appointments;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly IHolidayRepository? _holidays;
    private readonly IDoctorScheduleRepository? _schedules;

    public SlotService(
        IAppointmentRepository appointments,
        IOptions<ClinicSettings> clinicSettings,
        TimeProvider timeProvider,
        IHolidayRepository? holidays = null,
        IDoctorScheduleRepository? schedules = null)
    {
        _appointments = appointments;
        _timeProvider = timeProvider;
        _timeZone = ResolveTimeZone(clinicSettings.Value.TimeZone);
        _holidays = holidays;
        _schedules = schedules;
    }

    /// <summary>
    /// Single source of truth for free slots. Booking validation must call this method.
    /// Availability times are clinic wall-clock time and are converted to UTC here.
    /// </summary>
    public async Task<List<SlotDto>> GetFreeSlotsAsync(Doctor doctor, DateOnly date)
    {
        var windows = doctor.Availability
            .Where(window => window.DayOfWeek == (int)date.DayOfWeek)
            .ToList();

        if (windows.Count == 0)
        {
            return new List<SlotDto>();
        }

        if (await IsBlockedDayAsync(doctor, date))
        {
            return new List<SlotDto>();
        }

        var (fromUtc, toUtc) = GetUtcDayRange(date);

        var booked = await _appointments.GetByDoctorAndRangeAsync(
            doctor.Id,
            fromUtc,
            toUtc);
        var limits = await SessionLimitsAsync(doctor, date, booked);

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        return ComputeFreeSlots(doctor, date, booked, now, _timeZone)
            .Where(slot => !limits.Any(range => range.Remaining == 0 &&
                slot.StartTime >= range.StartUtc && slot.EndTime <= range.EndUtc))
            .ToList();
    }

    /// <summary>
    /// Returns every generated slot for the date with its availability state:
    /// Available, Booked, Past, or Blocked.
    /// </summary>
    public async Task<List<SlotDto>> GetSlotsAsync(Doctor doctor, DateOnly date, string? movingVisitId = null) =>
        (await InventoryAsync(doctor, date, movingVisitId)).Slots;

    public async Task<(List<SlotDto> Slots, int Places)> InventoryAsync(
        Doctor doctor, DateOnly date, string? movingVisitId = null)
    {
        var isBlocked = await IsBlockedDayAsync(doctor, date);
        var (fromUtc, toUtc) = GetUtcDayRange(date);
        var booked = await _appointments.GetByDoctorAndRangeAsync(doctor.Id, fromUtc, toUtc);
        // The original time remains occupied until the move succeeds. A move
        // within the same session does not require a second capacity place.
        var counted = movingVisitId is null ? booked : booked.Where(x => x.Id != movingVisitId).ToList();
        var limits = isBlocked ? [] : await SessionLimitsAsync(doctor, date, counted);
        var now = EnsureUtc(_timeProvider.GetUtcNow().UtcDateTime);

        var slots = new List<SlotDto>();

        foreach (var slot in EnumerateSlots(doctor, date, _timeZone))
        {
            var status = "Available";
            string? reason = null;

            if (slot.StartTime <= now)
            {
                status = "Past";
            }
            else if (booked.Any(appointment => Overlaps(slot.StartTime, slot.EndTime, appointment)))
            {
                status = "Booked";
            }
            else if (slot.StartTime < now.AddMinutes(30) || slot.StartTime > now.AddDays(30))
            {
                status = "Blocked";
                reason = "Book between 30 minutes and 30 days in advance.";
            }
            else if (isBlocked)
            {
                status = "Blocked";
                reason = "Holiday, leave, or doctor off day.";
            }
            else if (limits.Any(range => range.Remaining == 0 &&
                slot.StartTime >= range.StartUtc && slot.EndTime <= range.EndUtc))
            {
                status = "Blocked";
                reason = "Session capacity reached.";
            }

            slots.Add(new SlotDto
            {
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Status = status,
                Reason = reason
            });
        }

        // Several selectable times can share a single remaining session place.
        var available = slots.Where(s => s.Status == "Available").ToList();
        var places = available.Count;
        foreach (var limit in limits)
        {
            var choices = available.Count(s => s.StartTime >= limit.StartUtc && s.EndTime <= limit.EndUtc);
            places -= Math.Max(0, choices - limit.Remaining);
        }
        return (slots, places);
    }

    private record SessionLimit(DateTime StartUtc, DateTime EndUtc, int Remaining);

    private async Task<List<SessionLimit>> SessionLimitsAsync(
        Doctor doctor, DateOnly date, List<Appointment> booked)
    {
        var result = new List<SessionLimit>();

        if (_schedules is null)
        {
            return result;
        }

        var schedule = await _schedules.FindAsync(doctor.Id, (int)date.DayOfWeek);

        if (schedule is null || schedule.IsOff)
        {
            return result;
        }

        var active = booked
            .Where(appointment =>
                appointment.Status != AppointmentStatuses.Cancelled
                && appointment.Status != AppointmentStatuses.Rescheduled
                && appointment.Status != AppointmentStatuses.NoShow)
            .ToList();

        foreach (var session in schedule.Sessions)
        {
            if (session.MaxPatients <= 0)
            {
                continue;
            }

            var sessionStartLocal = date.ToDateTime(ParseTime(session.Start));
            var sessionEndLocal = date.ToDateTime(ParseTime(session.End));
            var sessionStartUtc = ToUtc(sessionStartLocal, _timeZone);
            var sessionEndUtc = ToUtc(sessionEndLocal, _timeZone);
            var count = active.Count(appointment =>
                appointment.StartTime < sessionEndUtc
                && appointment.EndTime > sessionStartUtc);

            result.Add(new(sessionStartUtc, sessionEndUtc, Math.Max(0, session.MaxPatients - count)));
        }

        return result;
    }

    private async Task<bool> IsBlockedDayAsync(Doctor doctor, DateOnly date)
    {
        if (!doctor.IsActive) return true;
        var departmentCode = doctor.DepartmentCode;
        var isEmergency = string.Equals(departmentCode, "EMR", StringComparison.OrdinalIgnoreCase);

        if (!isEmergency && _holidays is not null)
        {
            if (await _holidays.IsHolidayAsync(date, departmentCode))
            {
                return true;
            }
        }

        if (!isEmergency && _schedules is not null)
        {
            if (await _schedules.IsOnLeaveAsync(doctor.Id, date))
            {
                return true;
            }

            var schedule = await _schedules.FindAsync(doctor.Id, (int)date.DayOfWeek);

            if (schedule is not null && schedule.IsOff)
            {
                return true;
            }
        }

        return false;
    }

    public (DateTime FromUtc, DateTime ToUtc) GetUtcDayRange(DateOnly date)
    {
        var dayStartLocal = date.ToDateTime(TimeOnly.MinValue);
        var dayEndLocal = dayStartLocal.AddDays(1);

        return (ToUtc(dayStartLocal, _timeZone), ToUtc(dayEndLocal, _timeZone));
    }

    public DateOnly GetClinicDate(DateTime utc)
    {
        var clinicLocal = TimeZoneInfo.ConvertTimeFromUtc(EnsureUtc(utc), _timeZone);

        return DateOnly.FromDateTime(clinicLocal);
    }

    public string ClinicTime(DateTime utc) =>
        $"{TimeZoneInfo.ConvertTimeFromUtc(EnsureUtc(utc), _timeZone):yyyy-MM-dd HH:mm} ({_timeZone.Id})";

    public (DateTime From, DateTime To) ParseDay(string date)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day.Year is < 1900 or > 9998)
            throw Middleware.ApiException.Validation("Enter a day in yyyy-MM-dd format.");
        return GetUtcDayRange(day);
    }

    public DateTime SlotEnd(Doctor doctor, DateTime startUtc) =>
        EnumerateSlots(doctor, GetClinicDate(startUtc), _timeZone)
            .FirstOrDefault(s => s.StartTime == startUtc)?.EndTime
            ?? startUtc.AddMinutes(Math.Clamp(doctor.SlotMinutes, 5, 120));

    public bool IsWithinAvailability(Doctor doctor, DateTime startUtc, DateTime endUtc) =>
        IsWithinAvailability(doctor, startUtc, endUtc, _timeZone);

    public static bool IsWithinAvailability(
        Doctor doctor,
        DateTime startUtc,
        DateTime endUtc,
        TimeZoneInfo timeZone)
    {
        var normalizedStart = EnsureUtc(startUtc);
        var normalizedEnd = EnsureUtc(endUtc);

        if (normalizedEnd <= normalizedStart)
        {
            return false;
        }

        var localStart = TimeZoneInfo.ConvertTimeFromUtc(normalizedStart, timeZone);
        var date = DateOnly.FromDateTime(localStart);

        return EnumerateSlots(doctor, date, timeZone)
            .Any(slot => slot.StartTime == normalizedStart && slot.EndTime == normalizedEnd);
    }

    public static bool Overlaps(DateTime newStart, DateTime newEnd, Appointment existing) =>
        existing.Status != AppointmentStatuses.Cancelled &&
        newStart < existing.EndTime &&
        newEnd > existing.StartTime;

    public static bool OverlapsAny(
        IEnumerable<Appointment> appointments,
        DateTime newStart,
        DateTime newEnd,
        string? excludeAppointmentId = null)
    {
        return appointments.Any(appointment =>
            appointment.Id != excludeAppointmentId &&
            Overlaps(newStart, newEnd, appointment));
    }

    /// <summary>
    /// Pure slot computation: derives free slots from doctor availability, slot length,
    /// appointments, current UTC time, and the clinic time zone.
    /// </summary>
    public static List<SlotDto> ComputeFreeSlots(
        Doctor doctor,
        DateOnly date,
        IEnumerable<Appointment> appointments,
        DateTime utcNow,
        TimeZoneInfo timeZone)
    {
        var dayOfWeek = (int)date.DayOfWeek;
        var windows = doctor.Availability
            .Where(window => window.DayOfWeek == dayOfWeek)
            .ToList();

        if (windows.Count == 0)
        {
            return new List<SlotDto>();
        }

        var now = EnsureUtc(utcNow);
        var blockingAppointments = appointments
            .Where(appointment => appointment.Status != AppointmentStatuses.Cancelled)
            .ToList();

        return EnumerateSlots(doctor, date, timeZone)
            .Where(slot =>
                slot.StartTime > now &&
                !blockingAppointments.Any(appointment =>
                    Overlaps(slot.StartTime, slot.EndTime, appointment)))
            .OrderBy(slot => slot.StartTime)
            .Select(slot => new SlotDto
            {
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Status = "Available"
            })
            .ToList();
    }

    private static IEnumerable<SlotDto> EnumerateSlots(
        Doctor doctor,
        DateOnly date,
        TimeZoneInfo timeZone)
    {
        var dayOfWeek = (int)date.DayOfWeek;
        var windows = doctor.Availability
            .Where(window => window.DayOfWeek == dayOfWeek);

        foreach (var window in windows)
        {
            var slotMinutes = Math.Clamp(window.SlotMinutes ?? doctor.SlotMinutes, 5, 120);
            var windowStartLocal = date.ToDateTime(ParseTime(window.StartTime));
            var windowEndLocal = date.ToDateTime(ParseTime(window.EndTime));
            var cursor = windowStartLocal;

            while (cursor.AddMinutes(slotMinutes) <= windowEndLocal)
            {
                yield return new SlotDto
                {
                    StartTime = ToUtc(cursor, timeZone),
                    EndTime = ToUtc(cursor.AddMinutes(slotMinutes), timeZone)
                };

                cursor = cursor.AddMinutes(slotMinutes);
            }
        }
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static DateTime ToUtc(DateTime clinicLocal, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(clinicLocal, DateTimeKind.Unspecified);

        return TimeZoneInfo.ConvertTimeToUtc(unspecified, timeZone);
    }

    private static TimeOnly ParseTime(string value)
    {
        return TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Kolkata" : timeZoneId;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            throw new InvalidOperationException($"Clinic:TimeZone '{id}' was not found on this machine.");
        }
        catch (InvalidTimeZoneException)
        {
            throw new InvalidOperationException($"Clinic:TimeZone '{id}' is not a valid time zone.");
        }
    }
}
