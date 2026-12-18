using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IDepartmentRepository
{
    Task<Department?> FindByIdAsync(string id);

    Task<Department?> FindByNameAsync(string name);

    Task<Department?> FindByCodeAsync(string code);

    Task<List<Department>> ListAsync(string? search, int skip, int limit);

    Task<long> CountAsync(string? search);

    Task InsertAsync(Department department);

    Task UpdateAsync(Department department);

    Task<bool> DeleteAsync(string id);
}
