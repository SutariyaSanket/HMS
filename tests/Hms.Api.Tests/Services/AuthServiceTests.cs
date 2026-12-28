using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;

namespace Hms.Api.Tests.Services;

public class AuthServiceTests
{
    private readonly UserService _userService;
    private readonly FakePatientRepository _patientRepository = new();
    private readonly FakeTokenService _tokenService = new();

    public AuthServiceTests()
    {
        _userService = new UserService(new FakeUserRepository(), new PasswordHasher());
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorized_WhenPasswordIsWrong()
    {
        var service = CreateService();
        await _userService.CreateAsync("priya@example.com", "Secret123!", "Priya Nair", Roles.Patient);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.LoginAsync(new LoginRequest { Email = "priya@example.com", Password = "Wrong123!" }));

        Assert.Equal(401, exception.StatusCode);
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorized_WhenUserIsInactive()
    {
        var service = CreateService();
        await _userService.CreateAsync("priya@example.com", "Secret123!", "Priya Nair", Roles.Patient, isActive: false);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.LoginAsync(new LoginRequest { Email = "priya@example.com", Password = "Secret123!" }));

        Assert.Equal(401, exception.StatusCode);
    }

    [Fact]
    public async Task AuthenticateForLoginPageAsync_ReturnsInvalidCredentials_WhenPasswordWrong()
    {
        var service = CreateService();
        await _userService.CreateAsync("admin@hms.com", "Admin@123", "Rajesh Mehta", Roles.Admin);

        var (user, error) = await service.AuthenticateForLoginPageAsync(
            "admin@hms.com",
            "Wrong123",
            Roles.Admin);

        Assert.Null(user);
        Assert.Equal("Invalid email or password", error);
    }

    [Fact]
    public async Task AuthenticateForLoginPageAsync_ReturnsDisabled_WhenUserInactive()
    {
        var service = CreateService();
        await _userService.CreateAsync("admin@hms.com", "Admin@123", "Rajesh Mehta", Roles.Admin, isActive: false);

        var (user, error) = await service.AuthenticateForLoginPageAsync(
            "admin@hms.com",
            "Admin@123",
            Roles.Admin);

        Assert.Null(user);
        Assert.Equal("Account disabled", error);
    }

    [Fact]
    public async Task AuthenticateForLoginPageAsync_RejectsWrongRole()
    {
        var service = CreateService();
        await _userService.CreateAsync("patient@hms.com", "Patient@123", "Rohan Desai", Roles.Patient);
        await _userService.CreateAsync("doctor@hms.com", "Doctor@123", "Dr. Priya Sharma", Roles.Doctor);

        var (patient, patientError) = await service.AuthenticateForLoginPageAsync(
            "patient@hms.com",
            "Patient@123",
            Roles.Admin);
        var (doctor, doctorError) = await service.AuthenticateForLoginPageAsync(
            "doctor@hms.com",
            "Doctor@123",
            Roles.Admin);

        Assert.Null(patient);
        Assert.Equal("This login is for Admin accounts only.", patientError);
        Assert.Null(doctor);
        Assert.Equal("This login is for Admin accounts only.", doctorError);
    }

    [Fact]
    public async Task AuthenticateForLoginPageAsync_ReturnsUser_WhenCredentialsMatchPage()
    {
        var service = CreateService();
        var created = await _userService.CreateAsync("reception@hms.com", "Reception@123", "Anjali Patel", Roles.Receptionist);

        var (user, error) = await service.AuthenticateForLoginPageAsync(
            "reception@hms.com",
            "Reception@123",
            Roles.Receptionist);

        Assert.NotNull(user);
        Assert.Equal(created.Id, user!.Id);
        Assert.Null(error);
    }

    [Fact]
    public async Task AuthenticateForLoginPageAsync_ReturnsUser_WhenDoctorCredentialsMatch()
    {
        var service = CreateService();
        var created = await _userService.CreateAsync("doctor@hms.com", "Doctor@123", "Dr. Priya Sharma", Roles.Doctor);

        var (user, error) = await service.AuthenticateForLoginPageAsync(
            "doctor@hms.com",
            "Doctor@123",
            Roles.Doctor);

        Assert.NotNull(user);
        Assert.Equal(created.Id, user!.Id);
        Assert.Null(error);
    }

    [Fact]
    public async Task RegisterAsync_CreatesLinkedPatient_AndReturnsToken()
    {
        var service = CreateService();

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Email = "new@example.com",
            Password = "Secret123!",
            FullName = "Ananya Patel",
            DateOfBirth = new DateTime(2000, 5, 1),
            Gender = "Female",
            Phone = "9876543210"
        });

        Assert.Equal("new@example.com", response.User.Email);
        Assert.Equal(Roles.Patient, response.User.Role);
        Assert.Equal("test-token", response.Token);
        Assert.Single(_patientRepository.Patients);
        Assert.Equal(response.User.Id, _patientRepository.Patients[0].UserId);
    }

    private AuthService CreateService() =>
        new(_userService, _patientRepository, _tokenService);

    [Fact]
    public async Task RegistrationRequiresVerificationInsteadOfLinkingOnPhoneAndBirthDate()
    {
        var service = CreateService();
        var request = new RegisterRequest
        {
            FullName = "Demo", Phone = "9000000011", DateOfBirth = new DateTime(1999, 5, 1),
            Gender = "Other", Email = "first@example.invalid", Password = Guid.NewGuid().ToString()
        };
        var original = await service.RegisterAsync(request);
        request.Email = "second@example.invalid";
        var conflict = await Assert.ThrowsAsync<ApiException>(() => service.RegisterAsync(request));
        Assert.Equal(409, conflict.StatusCode);
        Assert.Equal(original.User.Id, Assert.Single(_patientRepository.Patients).UserId);
        Assert.Null(await _userService.FindByEmailAsync(request.Email));
    }

    private sealed class FakePatientRepository : IPatientRepository
    {
        public List<Patient> Patients { get; } = new();

        public Task<Patient?> FindByIdAsync(string id) =>
            Task.FromResult(Patients.FirstOrDefault(patient => patient.Id == id));

        public Task<Patient?> FindByUserIdAsync(string userId) =>
            Task.FromResult(Patients.FirstOrDefault(patient => patient.UserId == userId));

        public Task<Patient?> FindByPhoneAsync(string phone) =>
            Task.FromResult(Patients.FirstOrDefault(patient => patient.Phone == phone));

        public Task<Patient?> FindByUhidAsync(string uhid) =>
            Task.FromResult(Patients.FirstOrDefault(patient => patient.UHID == uhid));

        public Task<List<Patient>> ListAsync(string? search, int skip, int limit) =>
            Task.FromResult(Patients.Skip(skip).Take(limit).ToList());

        public Task<long> CountAsync(string? search) =>
            Task.FromResult((long)Patients.Count);

        public Task<bool> PossibleDuplicateAsync(string phone, DateTime birthDate) =>
            Task.FromResult(Patients.Any(p => p.Phone == phone && p.DateOfBirth == birthDate));

        public Task<(List<Patient> Items, long Total)> AssignedAsync(string doctorId, string? search, int skip, int limit) =>
            throw new NotSupportedException();

        public Task InsertAsync(Patient patient)
        {
            Patients.Add(patient);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Patient patient) => Task.CompletedTask;

        public Task<bool> DeleteAsync(string id) =>
            Task.FromResult(Patients.RemoveAll(patient => patient.Id == id) > 0);
    }

    private sealed class FakeTokenService : IJwtTokenService
    {
        public string CreateToken(User user) => "test-token";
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
