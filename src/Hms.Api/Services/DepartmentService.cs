using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class DepartmentService
{
    private readonly IDepartmentRepository _departments;
    private readonly IDoctorRepository _doctors;
    private readonly IAppointmentRepository? _appointments;

    public DepartmentService(IDepartmentRepository departments, IDoctorRepository doctors, IAppointmentRepository? appointments = null)
    {
        _departments = departments;
        _doctors = doctors;
        _appointments = appointments;
    }

    public async Task<PagedResult<DepartmentDto>> ListAsync(int page, int pageSize, string? search)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _departments.CountAsync(search);
        var departments = await _departments.ListAsync(search, (page - 1) * pageSize, pageSize);

        return new PagedResult<DepartmentDto>
        {
            Items = departments.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request)
    {
        var name = request.Name.Trim();
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (await _departments.FindByNameAsync(name) is not null)
        {
            throw ApiException.Conflict("A department with this name already exists.");
        }

        if (!string.IsNullOrWhiteSpace(code)
            && await _departments.FindByCodeAsync(code) is not null)
        {
            throw ApiException.Conflict("A department with this code already exists.");
        }

        var department = new Department
        {
            Code = code,
            Name = name,
            Description = request.Description?.Trim() ?? string.Empty,
            Floor = request.Floor?.Trim() ?? string.Empty,
            Rooms = request.Rooms?.Trim() ?? string.Empty,
            Type = string.IsNullOrWhiteSpace(request.Type) ? "OPD" : request.Type.Trim(),
            ConsultationFee = request.ConsultationFee,
            IsActive = true
        };

        await _departments.InsertAsync(department);

        return ToDto(department);
    }

    public async Task<DepartmentDto> UpdateAsync(string id, UpdateDepartmentRequest request)
    {
        EnsureValidId(id);

        var department = await _departments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Department not found.");

        var name = request.Name.Trim();
        var code = request.Code?.Trim().ToUpperInvariant() ?? department.Code;
        var existing = await _departments.FindByNameAsync(name);

        if (existing is not null && existing.Id != department.Id)
        {
            throw ApiException.Conflict("A department with this name already exists.");
        }

        if (!string.IsNullOrWhiteSpace(code))
        {
            var existingCode = await _departments.FindByCodeAsync(code);

            if (existingCode is not null && existingCode.Id != department.Id)
            {
                throw ApiException.Conflict("A department with this code already exists.");
            }
        }

        department.Code = code;
        department.Name = name;
        department.Description = request.Description?.Trim() ?? string.Empty;
        department.Floor = request.Floor?.Trim() ?? department.Floor;
        department.Rooms = request.Rooms?.Trim() ?? department.Rooms;
        department.Type = string.IsNullOrWhiteSpace(request.Type) ? department.Type : request.Type.Trim();
        department.ConsultationFee = request.ConsultationFee;
        department.IsActive = request.IsActive;

        await _departments.UpdateAsync(department);
        if (!department.IsActive && _appointments != null)
        {
            var doctors = await _doctors.ListAsync(id, null, 0, int.MaxValue);
            foreach (var doctor in doctors)
                await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctor.Id, DateTime.UtcNow, null);
        }

        return ToDto(department);
    }

    public async Task DeleteAsync(string id)
    {
        EnsureValidId(id);

        var department = await _departments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Department not found.");

        var doctorCount = await _doctors.CountByDepartmentAsync(department.Id);

        if (doctorCount > 0)
        {
            throw ApiException.Conflict(
                "This department still has doctors assigned and cannot be deleted.");
        }

        var deleted = await _departments.DeleteAsync(department.Id);

        if (!deleted)
        {
            throw ApiException.NotFound("Department not found.");
        }
    }

    public static DepartmentDto ToDto(Department department) => new()
    {
        Id = department.Id,
        Code = department.Code,
        Name = department.Name,
        Description = department.Description,
        Floor = department.Floor,
        Rooms = department.Rooms,
        Type = department.Type,
        HeadDoctorId = department.HeadDoctorId,
        ConsultationFee = department.ConsultationFee,
        IsActive = department.IsActive
    };

    private static void EnsureValidId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Department not found.");
        }
    }
}
