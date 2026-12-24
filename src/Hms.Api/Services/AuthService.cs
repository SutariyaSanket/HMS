using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;

namespace Hms.Api.Services;

public class AuthService
{
    private readonly UserService _userService;
    private readonly IPatientRepository _patientRepository;
    private readonly IJwtTokenService _tokenService;

    public AuthService(
        UserService userService,
        IPatientRepository patientRepository,
        IJwtTokenService tokenService)
    {
        _userService = userService;
        _patientRepository = patientRepository;
        _tokenService = tokenService;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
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
            DateOfBirth = DateTime.SpecifyKind(request.DateOfBirth.Date, DateTimeKind.Utc),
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
        bool isStaffPage)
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

        if (isStaffPage)
        {
            if (!IsStaffPortalRole(user.Role))
            {
                return user.Role == Roles.Patient
                    ? (null, "Please use Patient login.")
                    : (null, "Invalid email or password");
            }
        }
        else if (user.Role != Roles.Patient)
        {
            return (null, "Please use Admin login.");
        }

        return (user, null);
    }

    private static bool IsStaffPortalRole(string role) =>
        role == Roles.Admin || role == Roles.Doctor || role == Roles.Receptionist;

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
