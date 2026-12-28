using System.Globalization;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class DoctorService
{
    private readonly IDoctorRepository _doctors;
    private readonly IDepartmentRepository _departments;
    private readonly IUserRepository _users;
    private readonly UserService _userService;
    private readonly SlotService _slotService;
    private readonly IAppointmentRepository? _appointments;
    private readonly IDoctorScheduleRepository? _schedules;

    public DoctorService(
        IDoctorRepository doctors,
        IDepartmentRepository departments,
        IUserRepository users,
        UserService userService,
        SlotService slotService, IAppointmentRepository? appointments = null, IDoctorScheduleRepository? schedules = null)
    {
        _doctors = doctors;
        _departments = departments;
        _users = users;
        _userService = userService;
        _slotService = slotService;
        _appointments = appointments;
        _schedules = schedules;
    }

    public async Task<PagedResult<DoctorDto>> ListAsync(
        string? departmentId,
        int page,
        int pageSize,
        string? search)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _doctors.CountAsync(departmentId, search);
        var doctors = await _doctors.ListAsync(
            departmentId,
            search,
            (page - 1) * pageSize,
            pageSize);

        var items = new List<DoctorDto>();

        foreach (var doctor in doctors)
        {
            items.Add(await ToDtoAsync(doctor));
        }

        return new PagedResult<DoctorDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<DoctorDto> GetByIdAsync(string id)
    {
        EnsureValidId(id);

        var doctor = await _doctors.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Doctor not found.");

        return await ToDtoAsync(doctor);
    }

    public async Task<List<SlotDto>> GetSlotsAsync(string id, string? date, string? movingVisitId = null)
    {
        EnsureValidId(id);

        var doctor = await _doctors.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Doctor not found.");

        if (!DateOnly.TryParseExact(
                date,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDate))
        {
            throw ApiException.Validation("A valid date in YYYY-MM-DD format is required.");
        }

        if (parsedDate.Year is < 1900 or > 9998) throw ApiException.Validation("Invalid date.");
        if (await _departments.FindByIdAsync(doctor.DepartmentId) is { IsActive: false }) return [];
        return await _slotService.GetSlotsAsync(doctor, parsedDate, movingVisitId);
    }

    public async Task<DoctorDto> CreateAsync(CurrentUser current, CreateDoctorRequest request)
    {
        EnsureAdmin(current);

        var department = await GetDepartmentAsync(request.DepartmentId);
        var availability = ValidateAvailability(request.Availability);

        var registrationNo = request.RegistrationNo?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(registrationNo)
            && await _doctors.FindByRegistrationNoAsync(registrationNo) is not null)
        {
            throw ApiException.Conflict("A doctor with this registration number already exists.");
        }

        var user = await _userService.CreateAsync(
            request.Email,
            request.Password,
            request.FullName,
            Roles.Doctor);

        var doctor = new Doctor
        {
            UserId = user.Id,
            RegistrationNo = registrationNo,
            FullName = request.FullName.Trim(),
            Gender = request.Gender?.Trim() ?? string.Empty,
            DepartmentId = department.Id,
            DepartmentCode = department.Code,
            ExperienceYears = request.ExperienceYears,
            Phone = request.Phone?.Trim() ?? string.Empty,
            Email = request.Email.Trim().ToLowerInvariant(),
            Room = request.Room?.Trim() ?? string.Empty,
            IsActive = true,
            Specialization = request.Specialization.Trim(),
            Qualification = request.Qualification.Trim(),
            ConsultationFee = request.ConsultationFee,
            Availability = availability,
            SlotMinutes = request.SlotMinutes
        };

        try
        {
            await _doctors.InsertAsync(doctor);
        }
        catch
        {
            await _users.DeleteAsync(user.Id);
            throw;
        }

        return ToDto(doctor, department, user);
    }

    public async Task<DoctorDto> UpdateAsync(
        CurrentUser current,
        string id,
        UpdateDoctorRequest request)
    {
        EnsureAdmin(current);
        EnsureValidId(id);

        var doctor = await _doctors.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Doctor not found.");

        var department = await GetDepartmentAsync(request.DepartmentId);
        var availability = ValidateAvailability(request.Availability);

        var hoursChanged = doctor.SlotMinutes != request.SlotMinutes ||
            !doctor.Availability.Select(x => (x.DayOfWeek, x.StartTime, x.EndTime)).Order()
                .SequenceEqual(availability.Select(x => (x.DayOfWeek, x.StartTime, x.EndTime)).Order());
        var review = hoursChanged || !request.IsActive || doctor.DepartmentId != department.Id;
        doctor.DepartmentId = department.Id;
        doctor.DepartmentCode = department.Code;
        doctor.Specialization = request.Specialization.Trim();
        doctor.Qualification = request.Qualification.Trim();
        doctor.ConsultationFee = request.ConsultationFee;
        if (hoursChanged)
        {
            if (_schedules != null)
            {
                // Keep session capacities when editing hours from the older doctor form.
                var stored = await _schedules.ListByDoctorAsync(id);
                foreach (var day in stored)
                {
                    day.Sessions = availability.Where(x => x.DayOfWeek == day.DayOfWeek).Select(window =>
                    {
                        var prior = day.Sessions.FirstOrDefault(x => x.Start == window.StartTime && x.End == window.EndTime);
                        var minutes = prior != null && doctor.SlotMinutes == request.SlotMinutes
                            ? prior.SlotMinutes : request.SlotMinutes;
                        window.SlotMinutes = minutes;
                        return new ScheduleSession
                        {
                            Start = window.StartTime, End = window.EndTime, SlotMinutes = minutes,
                            MaxPatients = prior?.MaxPatients ?? Math.Max(1,
                                (int)(TimeSpan.Parse(window.EndTime) - TimeSpan.Parse(window.StartTime)).TotalMinutes / minutes)
                        };
                    }).ToList();
                    day.IsOff = day.Sessions.Count == 0;
                }
                if (stored.Count != 0) await _schedules.UpsertManyAsync(id, stored);
            }
            doctor.Availability = availability;
        }
        doctor.SlotMinutes = request.SlotMinutes;
        doctor.IsActive = request.IsActive;

        if (!string.IsNullOrWhiteSpace(request.FullName))
        {
            doctor.FullName = request.FullName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.RegistrationNo))
        {
            doctor.RegistrationNo = request.RegistrationNo.Trim();
        }

        if (request.Gender is not null)
        {
            doctor.Gender = request.Gender.Trim();
        }

        if (request.Phone is not null)
        {
            doctor.Phone = request.Phone.Trim();
        }

        if (request.Room is not null)
        {
            doctor.Room = request.Room.Trim();
        }

        if (request.ExperienceYears >= 0)
        {
            doctor.ExperienceYears = request.ExperienceYears;
        }

        await _doctors.UpdateAsync(doctor);

        var user = await _users.FindByIdAsync(doctor.UserId);
        if (user != null && (user.IsActive != doctor.IsActive || user.FullName != doctor.FullName))
        {
            if (user.IsActive && !doctor.IsActive) user.SessionVersion++;
            user.IsActive = doctor.IsActive;
            user.FullName = doctor.FullName;
            await _users.UpdateAsync(user);
        }
        if (review && _appointments != null)
            await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctor.Id, DateTime.UtcNow, null);
        return ToDto(doctor, department, user);
    }

    public async Task DeactivateAsync(CurrentUser current, string id)
    {
        EnsureAdmin(current);
        EnsureValidId(id);

        var doctor = await _doctors.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Doctor not found.");

        if (_appointments != null)
            await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctor.Id, DateTime.UtcNow, null);
        doctor.IsActive = false;
        await _doctors.UpdateAsync(doctor);

        if (!string.IsNullOrWhiteSpace(doctor.UserId))
        {
            var user = await _users.FindByIdAsync(doctor.UserId);

            if (user is not null)
            {
                if (user.IsActive) user.SessionVersion++;
                user.IsActive = false;
                await _users.UpdateAsync(user);
            }
        }
    }

    private async Task<DoctorDto> ToDtoAsync(Doctor doctor)
    {
        var department = await _departments.FindByIdAsync(doctor.DepartmentId);
        var user = await _users.FindByIdAsync(doctor.UserId);

        return ToDto(doctor, department, user);
    }

    private static DoctorDto ToDto(Doctor doctor, Department? department, User? user) => new()
    {
        Id = doctor.Id,
        UserId = doctor.UserId,
        RegistrationNo = doctor.RegistrationNo,
        FullName = user?.FullName ?? doctor.FullName,
        Email = user?.Email ?? doctor.Email,
        Gender = doctor.Gender,
        DepartmentId = doctor.DepartmentId,
        DepartmentCode = doctor.DepartmentCode,
        DepartmentName = department?.Name ?? string.Empty,
        Specialization = doctor.Specialization,
        Qualification = doctor.Qualification,
        ExperienceYears = doctor.ExperienceYears,
        Phone = doctor.Phone,
        Room = doctor.Room,
        IsActive = doctor.IsActive,
        ConsultationFee = doctor.ConsultationFee,
        Availability = doctor.Availability
            .Select(slot => new AvailabilityDto
            {
                DayOfWeek = slot.DayOfWeek,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime
            })
            .ToList(),
        SlotMinutes = doctor.SlotMinutes
    };

    private async Task<Department> GetDepartmentAsync(string departmentId)
    {
        if (!ObjectId.TryParse(departmentId, out _))
        {
            throw ApiException.Validation("Department not found.");
        }

        return await _departments.FindByIdAsync(departmentId)
            ?? throw ApiException.Validation("Department not found.");
    }

    private static List<AvailabilitySlot> ValidateAvailability(List<AvailabilityDto> availability)
    {
        var windows = new List<(int DayOfWeek, TimeSpan Start, TimeSpan End)>();

        foreach (var entry in availability)
        {
            if (entry.DayOfWeek is < 0 or > 6)
            {
                throw ApiException.Validation("DayOfWeek must be between 0 and 6.");
            }

            if (!TimeSpan.TryParseExact(entry.StartTime, @"hh\:mm", CultureInfo.InvariantCulture, out var start)
                || !TimeSpan.TryParseExact(entry.EndTime, @"hh\:mm", CultureInfo.InvariantCulture, out var end))
            {
                throw ApiException.Validation("Availability times must use HH:mm format.");
            }

            if (start >= end)
            {
                throw ApiException.Validation("Availability start time must be before the end time.");
            }

            windows.Add((entry.DayOfWeek, start, end));
        }

        foreach (var day in windows.GroupBy(window => window.DayOfWeek))
        {
            var ordered = day.OrderBy(window => window.Start).ToList();

            for (var index = 1; index < ordered.Count; index++)
            {
                if (ordered[index].Start < ordered[index - 1].End)
                {
                    throw ApiException.Validation(
                        "Availability ranges must not overlap on the same day.");
                }
            }
        }

        return windows
            .Select(window => new AvailabilitySlot
            {
                DayOfWeek = window.DayOfWeek,
                StartTime = window.Start.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                EndTime = window.End.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
            })
            .ToList();
    }

    private static void EnsureAdmin(CurrentUser current)
    {
        if (current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only administrators can manage doctors.");
        }
    }

    private static void EnsureValidId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Doctor not found.");
        }
    }
}
