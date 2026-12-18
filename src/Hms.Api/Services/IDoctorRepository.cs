using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IDoctorRepository
{
    Task<Doctor?> FindByIdAsync(string id);

    Task<Doctor?> FindByUserIdAsync(string userId);

    Task<Doctor?> FindByRegistrationNoAsync(string registrationNo);

    Task<Doctor?> FindByDepartmentCodeAsync(string departmentCode);

    Task<List<Doctor>> ListAsync(string? departmentId, string? search, int skip, int limit);

    Task<long> CountAsync(string? departmentId, string? search);

    Task<long> CountByDepartmentAsync(string departmentId);

    Task InsertAsync(Doctor doctor);

    Task UpdateAsync(Doctor doctor);
}
