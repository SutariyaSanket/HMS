using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class UserService
{
    private readonly IUserRepository _repository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IDoctorRepository? _doctors;
    private readonly IAppointmentRepository? _appointments;

    public UserService(IUserRepository repository, IPasswordHasher passwordHasher,
        IDoctorRepository? doctors = null, IAppointmentRepository? appointments = null)
    {
        _repository = repository;
        _passwordHasher = passwordHasher;
        _doctors = doctors;
        _appointments = appointments;
    }

    public async Task<User> CreateAsync(
        string email,
        string password,
        string fullName,
        string role,
        bool isActive = true,
        string? phone = null)
    {
        var normalizedEmail = NormalizeEmail(email);

        if (await _repository.FindByEmailAsync(normalizedEmail) is not null)
        {
            throw ApiException.Conflict("A user with this email already exists.");
        }

        var user = new User
        {
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.Hash(password),
            FullName = fullName.Trim(),
            Role = role,
            Phone = phone?.Trim() ?? string.Empty,
            IsActive = isActive
        };

        try
        {
            await _repository.InsertAsync(user);
        }
        catch (MongoDuplicateKeyException)
        {
            throw ApiException.Conflict("A user with this email already exists.");
        }

        return user;
    }

    public async Task<PagedResult<UserDto>> ListAsync(int page, int pageSize, string? search)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _repository.CountAsync(search);
        var users = await _repository.ListAsync(search, (page - 1) * pageSize, pageSize);

        return new PagedResult<UserDto>
        {
            Items = users.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<UserDto> SetActiveAsync(string id, bool isActive)
    {
        var user = await _repository.FindByIdAsync(id)
            ?? throw ApiException.NotFound("User not found.");

        if (!isActive && user.IsActive)
        {
            if (user.Role == Roles.Admin && await _repository.CountActiveAdminsAsync() <= 1)
                throw ApiException.Conflict("Keep at least one administrator active.");
            user.SessionVersion++;
        }
        user.IsActive = isActive;
        await _repository.UpdateAsync(user);
        if (user.Role == Roles.Doctor && _doctors != null &&
            await _doctors.FindByUserIdAsync(id) is { } doctor)
        {
            doctor.IsActive = isActive;
            await _doctors.UpdateAsync(doctor);
            if (!isActive && _appointments != null)
                await _appointments.FlagFutureAppointmentsForRescheduleAsync(doctor.Id, DateTime.UtcNow, null);
        }

        return ToDto(user);
    }

    public Task<User?> FindByEmailAsync(string email) =>
        _repository.FindByEmailAsync(NormalizeEmail(email));

    public Task<User?> FindByIdAsync(string id) =>
        _repository.FindByIdAsync(id);

    public Task<bool> DeleteAsync(string id) =>
        _repository.DeleteAsync(id);

    public bool VerifyPassword(User user, string password) =>
        _passwordHasher.Verify(password, user.PasswordHash);

    public static UserDto ToDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive
    };

    public static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();
}
