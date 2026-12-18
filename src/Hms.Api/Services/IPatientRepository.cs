using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IPatientRepository
{
    Task<Patient?> FindByIdAsync(string id);

    Task<Patient?> FindByUserIdAsync(string userId);

    Task<Patient?> FindByPhoneAsync(string phone);

    Task<Patient?> FindByUhidAsync(string uhid);

    Task<List<Patient>> ListAsync(string? search, int skip, int limit);

    Task<long> CountAsync(string? search);

    Task InsertAsync(Patient patient);

    Task UpdateAsync(Patient patient);

    Task<bool> DeleteAsync(string id);
}
