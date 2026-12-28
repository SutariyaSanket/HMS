using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;

namespace Hms.Api.Services;

public class AuthService
{
    private readonly UserService _userService;
    private readonly IPatientRepository _patientRepository;
    private readonly IJwtTokenService _tokenService;
    private readonly PatientLinkService? _links;

    public AuthService(
        UserService userService,
        IPatientRepository patientRepository,
        IJwtTokenService tokenService, PatientLinkService? links = null)
    {
        _userService = userService;
        _patientRepository = patientRepository;
        _tokenService = tokenService;
        _links = links;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var birthDate = PatientService.NormalizeDateOfBirth(request.DateOfBirth);
        if (!string.IsNullOrWhiteSpace(request.RegistrationCode))
        {
            if (_links == null) throw ApiException.Conflict("Registration verification unavailable.");
            return BuildResponse(await _links.RedeemAsync(request, birthDate));
        }
        if (await _patientRepository.PossibleDuplicateAsync(request.Phone.Trim(), birthDate))
            throw ApiException.Conflict("Sign in or verify your identity with reception before registering.");
        var user = await _userService.CreateAsync(
            request.Email,
            request.Password,
            request.FullName,
            Roles.Patient);

        var patient = new Patient
        {
            UserId = user.Id,
            UHID = PatientService.GenerateUhid(),
            FullName = request.FullName.Trim(),
            DateOfBirth = birthDate,
            Gender = request.Gender,
            Phone = request.Phone.Trim(),
            Address = request.Address?.Trim() ?? string.Empty,
            BloodGroup = request.BloodGroup,
            Allergies = string.IsNullOrWhiteSpace(request.Allergies) ? "None known" : request.Allergies.Trim(),
            RegisteredOn = DateTime.UtcNow
        };

        try
        {
            await _patientRepository.InsertAsync(patient);
        }
        catch
        {
            await _userService.DeleteAsync(user.Id);
            throw;
        }

        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _userService.FindByEmailAsync(request.Email);

        if (user is null || !_userService.VerifyPassword(user, request.Password))
        {
            throw ApiException.Unauthorized("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw ApiException.Unauthorized("This account is deactivated.");
        }

        return BuildResponse(user);
    }

    public async Task<(User? User, string? ErrorMessage)> AuthenticateForLoginPageAsync(
        string email,
        string password,
        string expectedRole)
    {
        var user = await _userService.FindByEmailAsync(email);

        if (user is null || !_userService.VerifyPassword(user, password))
        {
            return (null, "Invalid email or password");
        }

        if (!user.IsActive)
        {
            return (null, "Account disabled");
        }

        if (!string.Equals(user.Role, expectedRole, StringComparison.OrdinalIgnoreCase))
        {
            return (null, $"This login is for {expectedRole} accounts only.");
        }

        return (user, null);
    }

    private AuthResponse BuildResponse(User user) => new()
    {
        Token = _tokenService.CreateToken(user),
        User = ToSummary(user)
    };

    public static UserSummaryDto ToSummary(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role
    };
}
