using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;

namespace Hms.Api.Tests.Services;

public class UserServiceTests
{
    private readonly FakeUserRepository _repository = new();
    private readonly PasswordHasher _hasher = new();

    private UserService CreateService() => new(_repository, _hasher);

    [Fact]
    public void Hash_ProducesDifferentHashForSamePassword()
    {
        var first = _hasher.Hash("Secret123!");
        var second = _hasher.Hash("Secret123!");

        Assert.NotEqual(first, second);
        Assert.NotEqual("Secret123!", first);
    }

    [Fact]
    public void Verify_AcceptsCorrectPassword_AndRejectsWrongOne()
    {
        var hash = _hasher.Hash("Secret123!");

        Assert.True(_hasher.Verify("Secret123!", hash));
        Assert.False(_hasher.Verify("secret123!", hash));
        Assert.False(_hasher.Verify("Secret123!", "not-a-bcrypt-hash"));
    }

    [Fact]
    public async Task CreateAsync_StoresHashedPasswordAndNormalizedEmail()
    {
        var service = CreateService();

        var user = await service.CreateAsync("  Priya@Example.COM ", "Secret123!", "Priya Nair", Roles.Patient);

        Assert.Equal("priya@example.com", user.Email);
        Assert.NotEqual("Secret123!", user.PasswordHash);
        Assert.True(service.VerifyPassword(user, "Secret123!"));
        Assert.Equal("Priya Nair", user.FullName);
        Assert.Equal(Roles.Patient, user.Role);
        Assert.True(user.IsActive);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenEmailAlreadyExists()
    {
        var service = CreateService();
        await service.CreateAsync("priya@example.com", "Secret123!", "Priya Nair", Roles.Patient);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync("PRIYA@example.com", "Other123!", "Aditi Rao", Roles.Doctor));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
    }

    [Fact]
    public async Task SetActiveAsync_ThrowsNotFound_ForUnknownUser()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.SetActiveAsync("missing-id", false));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task FindByEmailAsync_IsCaseInsensitive()
    {
        var service = CreateService();
        await service.CreateAsync("rohan@example.com", "Secret123!", "Rohan Verma", Roles.Receptionist);

        var found = await service.FindByEmailAsync("ROHAN@EXAMPLE.COM");

        Assert.NotNull(found);
        Assert.Equal("rohan@example.com", found!.Email);
    }

    [Fact]
    public async Task LastAdminIsProtectedAndRetiredSessionsStayInvalid()
    {
        var service = CreateService();
        var first = await service.CreateAsync("first@example.invalid", Guid.NewGuid().ToString(), "One", Roles.Admin);
        var conflict = await Assert.ThrowsAsync<ApiException>(() => service.SetActiveAsync(first.Id, false));
        Assert.Equal(409, conflict.StatusCode);
        Assert.True(first.IsActive);
        await service.CreateAsync("second@example.invalid", Guid.NewGuid().ToString(), "Two", Roles.Admin);
        await service.SetActiveAsync(first.Id, false);
        await service.SetActiveAsync(first.Id, true);
        Assert.Equal(1, first.SessionVersion);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        private readonly List<User> _users = new();

        public Task<User?> FindByIdAsync(string id) =>
            Task.FromResult(_users.FirstOrDefault(user => user.Id == id));

        public Task<User?> FindByEmailAsync(string email) =>
            Task.FromResult(_users.FirstOrDefault(user => user.Email == email));

        public Task<List<User>> ListAsync(string? search, int skip, int limit) =>
            Task.FromResult(_users.Skip(skip).Take(limit).ToList());

        public Task<long> CountAsync(string? search) =>
            Task.FromResult((long)_users.Count);

        public Task<long> CountActiveAdminsAsync() =>
            Task.FromResult(_users.LongCount(x => x.Role == Roles.Admin && x.IsActive));

        public Task InsertAsync(User user)
        {
            _users.Add(user);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(User user) => Task.CompletedTask;

        public Task<bool> DeleteAsync(string id)
        {
            var removed = _users.RemoveAll(user => user.Id == id);
            return Task.FromResult(removed > 0);
        }
    }
}
