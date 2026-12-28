using System.Globalization;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class SchedulingService
{
    private readonly IDoctorScheduleRepository _schedules;
    private readonly IHolidayRepository _holidays;
    private readonly IDoctorRepository _doctors;
    private readonly IAppointmentRepository _appointments;
    private readonly SlotService _slotService;
    private readonly TimeProvider _timeProvider;

    public SchedulingService(
        IDoctorScheduleRepository schedules,
        IHolidayRepository holidays,
        IDoctorRepository doctors,
        IAppointmentRepository appointments,
        SlotService slotService,
        TimeProvider timeProvider)
    {
        _schedules = schedules;
        _holidays = holidays;
        _doctors = doctors;
        _appointments = appointments;
        _slotService = slotService;
        _timeProvider = timeProvider;
    }

    public async Task<List<DoctorScheduleDto>> GetDoctorScheduleAsync(string doctorId)
    {
        EnsureValidDoctorId(doctorId);
        var doctor = await _doctors.FindByIdAsync(doctorId)
            ?? throw ApiException.NotFound("Doctor not found.");
        var stored = await _schedules.ListByDoctorAsync(doctorId);

        if (stored.Count == 0)
        {
            return BuildFromAvailability(doctor);
        }

        return stored.Select(ToDto).Concat(BuildFromAvailability(doctor)
            .Where(day => stored.All(saved => saved.DayOfWeek != day.DayOfWeek)))
            .OrderBy(day => day.DayOfWeek).ToList();
    }

    public async Task<List<DoctorScheduleDto>> UpdateDoctorScheduleAsync(
        CurrentUser current,
        string doctorId,
        List<DoctorScheduleDto> request)
    {
        EnsureAdmin(current);
        EnsureValidDoctorId(doctorId);
        var doctor = await _doctors.FindByIdAsync(doctorId)
            ?? throw ApiException.NotFound("Doctor not found.");

        if (request is null || request.Count == 0)
        {
            throw ApiException.Validation("At least one schedule day is required.");
        }

        var seenDays = new HashSet<int>();
        var schedules = new List<DoctorSchedule>();
        var availability = new List<AvailabilitySlot>();
        int? slotMinutes = null;

        foreach (var day in request)
        {
            if (day.DayOfWeek is < 0 or > 6)
            {
                throw ApiException.Validation("DayOfWeek must be between 0 and 6.");
            }

            if (!seenDays.Add(day.DayOfWeek))
            {
                throw ApiException.Validation("Duplicate day in schedule.");
            }

            var sessions = new List<ScheduleSession>();

            if (!day.IsOff)
            {
                var ordered = new List<(TimeSpan Start, TimeSpan End, ScheduleSession Session)>();

                foreach (var session in day.Sessions ?? new List<ScheduleSessionDto>())
                {
                    if (!TimeSpan.TryParseExact(session.Start, @"hh\:mm", CultureInfo.InvariantCulture, out var start)
                        || !TimeSpan.TryParseExact(session.End, @"hh\:mm", CultureInfo.InvariantCulture, out var end))
                    {
                        throw ApiException.Validation("Session times must use HH:mm format.");
                    }

                    if (start >= end || (end - start).TotalMinutes < session.SlotMinutes)
                    {
                        throw ApiException.Validation("A session must fit at least one slot.");
                    }

                    ordered.Add((start, end, new ScheduleSession
                    {
                        Start = session.Start,
                        End = session.End,
                        SlotMinutes = session.SlotMinutes,
                        MaxPatients = session.MaxPatients
                    }));
                }

                ordered = ordered.OrderBy(item => item.Start).ToList();

                for (var index = 1; index < ordered.Count; index++)
                {
                    if (ordered[index].Start < ordered[index - 1].End)
                    {
                        throw ApiException.Validation("Sessions must not overlap on the same day.");
                    }
                }

                foreach (var item in ordered)
                {
                    sessions.Add(item.Session);
                    availability.Add(new AvailabilitySlot
                    {
                        DayOfWeek = day.DayOfWeek,
                        StartTime = item.Session.Start,
                        SlotMinutes = item.Session.SlotMinutes,
                        EndTime = item.Session.End
                    });
                    slotMinutes ??= item.Session.SlotMinutes;
                }
            }

            schedules.Add(new DoctorSchedule
            {
                DoctorId = doctorId,
                DayOfWeek = day.DayOfWeek,
                Sessions = sessions,
                IsOff = day.IsOff
            });
        }

        var previous = await GetDoctorScheduleAsync(doctorId);
        var changed = schedules.Where(day => !previous.Any(old => old.DayOfWeek == day.DayOfWeek &&
            old.IsOff == day.IsOff && old.Sessions.Select(s => (s.Start, s.End, s.SlotMinutes, s.MaxPatients))
                .SequenceEqual(day.Sessions.Select(s => (s.Start, s.End, s.SlotMinutes, s.MaxPatients)))))
            .Select(day => day.DayOfWeek).ToHashSet();
        foreach (var window in doctor.Availability.Where(w => !seenDays.Contains(w.DayOfWeek)))
        {
            window.SlotMinutes ??= doctor.SlotMinutes;
            availability.Add(window);
        }
        await _schedules.UpsertManyAsync(doctorId, schedules);
        doctor.Availability = availability;

        if (slotMinutes.HasValue)
        {
            doctor.SlotMinutes = slotMinutes.Value;
        }

        await _doctors.UpdateAsync(doctor);

        // Preserve bookings and surface changed days for review within the booking horizon.
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var today = _slotService.GetClinicDate(now);
        for (var date = today; date <= today.AddDays(30); date = date.AddDays(1))
        {
            if (!changed.Contains((int)date.DayOfWeek)) continue;
            var (from, to) = _slotService.GetUtcDayRange(date);
            await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctorId, from < now ? now : from, to);
        }

        return schedules.Select(ToDto).OrderBy(day => day.DayOfWeek).ToList();
    }

    public async Task<object> SetDoctorLeaveAsync(
        CurrentUser current,
        string doctorId,
        DoctorLeaveRequest request)
    {
        EnsureAdmin(current);
        EnsureValidDoctorId(doctorId);
        _ = await _doctors.FindByIdAsync(doctorId)
            ?? throw ApiException.NotFound("Doctor not found.");

        var start = DateOnly.FromDateTime(request.StartDate);
        var end = DateOnly.FromDateTime(request.EndDate);

        if (start.Year < 1900 || end.Year > 9998) throw ApiException.Validation("Invalid leave dates.");
        if (end < start)
        {
            throw ApiException.Validation("End date must be on or after start date.");
        }

        if (end.DayNumber - start.DayNumber > 60)
        {
            throw ApiException.Validation("Leave range cannot exceed 60 days.");
        }

        var inserted = 0;

        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (await _schedules.IsOnLeaveAsync(doctorId, date))
            {
                continue;
            }

            await _schedules.InsertLeaveAsync(new DoctorLeave
            {
                DoctorId = doctorId,
                Date = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
                Reason = request.Reason?.Trim() ?? string.Empty
            });
            inserted++;
        }

        var (fromUtc, _) = _slotService.GetUtcDayRange(start);
        var (_, toUtc) = _slotService.GetUtcDayRange(end);
        var flagged = await _appointments.FlagFutureAppointmentsForRescheduleAsync(
            doctorId,
            fromUtc,
            toUtc);

        return new
        {
            doctorId,
            leaveDaysAdded = inserted,
            appointmentsFlagged = flagged
        };
    }

    public async Task<PagedResult<HolidayDto>> ListHolidaysAsync(int page, int pageSize)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);
        var total = await _holidays.CountAsync();
        var holidays = await _holidays.ListAsync((page - 1) * pageSize, pageSize);

        return new PagedResult<HolidayDto>
        {
            Items = holidays.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<HolidayDto> CreateHolidayAsync(CurrentUser current, HolidayRequest request)
    {
        EnsureAdmin(current);
        var holiday = new Holiday
        {
            Date = ParseHolidayDate(request.Date),
            Name = request.Name?.Trim() ?? string.Empty,
            AppliesTo = string.IsNullOrWhiteSpace(request.AppliesTo) ? "All" : request.AppliesTo.Trim(),
            RecurringAnnual = request.RecurringAnnual
        };

        await _holidays.InsertAsync(holiday);
        await FlagHolidayAsync(holiday);
        return ToDto(holiday);
    }

    public async Task<HolidayDto> UpdateHolidayAsync(
        CurrentUser current,
        string id,
        HolidayRequest request)
    {
        EnsureAdmin(current);
        var holiday = await _holidays.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Holiday not found.");

        holiday.Date = ParseHolidayDate(request.Date);
        holiday.Name = request.Name?.Trim() ?? string.Empty;
        holiday.AppliesTo = string.IsNullOrWhiteSpace(request.AppliesTo) ? "All" : request.AppliesTo.Trim();
        holiday.RecurringAnnual = request.RecurringAnnual;
        await _holidays.UpdateAsync(holiday);
        await FlagHolidayAsync(holiday);
        return ToDto(holiday);
    }

    private async Task FlagHolidayAsync(Holiday holiday)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var today = _slotService.GetClinicDate(now);
        var date = DateOnly.FromDateTime(holiday.Date);
        if (holiday.RecurringAnnual)
        {
            var match = Enumerable.Range(0, 31).Select(today.AddDays)
                .FirstOrDefault(day => day.Month == date.Month && day.Day == date.Day);
            if (match == default) return;
            date = match;
        }
        if (date < today || date > today.AddDays(30)) return;
        var (from, to) = _slotService.GetUtcDayRange(date);
        var doctors = await _doctors.ListAsync(null, null, 0, int.MaxValue);
        foreach (var doctor in doctors)
        {
            if (string.Equals(doctor.DepartmentCode, "EMR", StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(holiday.AppliesTo, "All", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(holiday.AppliesTo, doctor.DepartmentCode, StringComparison.OrdinalIgnoreCase)) continue;
            await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctor.Id, from < now ? now : from, to);
        }
    }

    public async Task DeleteHolidayAsync(CurrentUser current, string id)
    {
        EnsureAdmin(current);
        var deleted = await _holidays.DeleteAsync(id);

        if (!deleted)
        {
            throw ApiException.NotFound("Holiday not found.");
        }
    }

    private static List<DoctorScheduleDto> BuildFromAvailability(Doctor doctor)
    {
        var result = new List<DoctorScheduleDto>();

        for (var day = 0; day <= 6; day++)
        {
            var windows = doctor.Availability
                .Where(window => window.DayOfWeek == day)
                .ToList();

            result.Add(new DoctorScheduleDto
            {
                DayOfWeek = day,
                IsOff = windows.Count == 0,
                Sessions = windows.Select(window => new ScheduleSessionDto
                {
                    Start = window.StartTime,
                    End = window.EndTime,
                    SlotMinutes = window.SlotMinutes ?? doctor.SlotMinutes,
                    MaxPatients = Math.Max(1, (int)((TimeSpan.Parse(window.EndTime) - TimeSpan.Parse(window.StartTime)).TotalMinutes / (window.SlotMinutes ?? doctor.SlotMinutes)))
                }).ToList()
            });
        }

        return result;
    }

    private static DoctorScheduleDto ToDto(DoctorSchedule schedule) => new()
    {
        DayOfWeek = schedule.DayOfWeek,
        IsOff = schedule.IsOff,
        Sessions = schedule.Sessions.Select(session => new ScheduleSessionDto
        {
            Start = session.Start,
            End = session.End,
            SlotMinutes = session.SlotMinutes,
            MaxPatients = session.MaxPatients
        }).ToList()
    };

    private static HolidayDto ToDto(Holiday holiday) => new()
    {
        Id = holiday.Id,
        Date = holiday.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Name = holiday.Name,
        AppliesTo = holiday.AppliesTo,
        RecurringAnnual = holiday.RecurringAnnual
    };

    private static DateTime ParseHolidayDate(string value)
    {
        if (!DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            throw ApiException.Validation("Holiday date must use YYYY-MM-DD format.");
        }

        return DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
    }

    private static void EnsureAdmin(CurrentUser current)
    {
        if (current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only administrators can manage schedules and holidays.");
        }
    }

    private static void EnsureValidDoctorId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Doctor not found.");
        }
    }
}
