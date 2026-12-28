using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(string id);

    Task<User?> FindByEmailAsync(string email);

    Task<List<User>> ListAsync(string? search, int skip, int limit);

    Task<long> CountAsync(string? search);

    Task<long> CountActiveAdminsAsync();

    Task InsertAsync(User user);

    Task UpdateAsync(User user);

    Task<bool> DeleteAsync(string id);
}
