using System.Security.Claims;
using Hms.Api.Models;
using Hms.Api.Services;
using Hms.Api.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

public class PortalController : Controller
{
    private sealed record LoginPageDefinition(
        bool IsStaffPage,
        string Title,
        string FormAction,
        bool ShowRegisterLink);

    private static readonly Dictionary<string, LoginPageDefinition> LoginPages =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["patient"] = new(
                false,
                "Patient Login",
                "/auth/login/patient",
                true),
            ["admin"] = new(
                true,
                "Admin Login",
                "/auth/login/admin",
                false)
        };

    private readonly AuthService _authService;

    public PortalController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpGet("/patient/login")]
    public IActionResult PatientLogin()
    {
        return LoginPage("patient");
    }

    [HttpGet("/admin/login")]
    public IActionResult AdminLogin()
    {
        return LoginPage("admin");
    }

    [HttpGet("/doctor/login")]
    [HttpGet("/reception/login")]
    public IActionResult LegacyStaffLogin()
    {
        return Redirect("/admin/login");
    }

    [HttpPost("/auth/login/{page}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginAsync(
        string page,
        [FromForm] string? email,
        [FromForm] string? password)
    {
        if (!LoginPages.TryGetValue(page, out var definition))
        {
            return NotFound();
        }

        var normalizedEmail = email?.Trim() ?? string.Empty;
        var (user, errorMessage) = await _authService.AuthenticateForLoginPageAsync(
            normalizedEmail,
            password ?? string.Empty,
            definition.IsStaffPage);

        if (user is null)
        {
            var model = BuildLoginModel(definition);
            model.Email = normalizedEmail;
            model.ErrorMessage = errorMessage;
            return View("Login", model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });

        return LocalRedirect(DashboardPathForRole(user.Role));
    }

    [HttpPost("/auth/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/");
    }

    [HttpGet("/auth/denied")]
    public IActionResult Denied()
    {
        return View();
    }

    [HttpGet("/admin/dashboard")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = Roles.Admin)]
    public IActionResult AdminDashboard()
    {
        return DashboardView(Roles.Admin);
    }

    [HttpGet("/doctor/dashboard")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = Roles.Doctor)]
    public IActionResult DoctorDashboard()
    {
        return DashboardView(Roles.Doctor);
    }

    [HttpGet("/reception/dashboard")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = Roles.Receptionist)]
    public IActionResult ReceptionDashboard()
    {
        return DashboardView(Roles.Receptionist);
    }

    [HttpGet("/patient/dashboard")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = Roles.Patient)]
    public IActionResult PatientDashboard()
    {
        return DashboardView(Roles.Patient);
    }

    private IActionResult LoginPage(string page)
    {
        if (!LoginPages.TryGetValue(page, out var definition))
        {
            return NotFound();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(DashboardPathForRole(User.FindFirstValue(ClaimTypes.Role)));
        }

        return View("Login", BuildLoginModel(definition));
    }

    private IActionResult DashboardView(string role)
    {
        var model = new PortalDashboardViewModel
        {
            FullName = User.Identity?.Name ?? "User",
            Role = role
        };

        return View("Dashboard", model);
    }

    private static RoleLoginViewModel BuildLoginModel(LoginPageDefinition definition) => new()
    {
        Title = definition.Title,
        Subtitle = "Sign in to your hospital workspace.",
        ActiveTab = definition.IsStaffPage ? "Admin" : "Patient",
        FormAction = definition.FormAction,
        ShowRegisterLink = definition.ShowRegisterLink
    };

    private static string DashboardPathForRole(string? role) => role switch
    {
        Roles.Admin => "/admin/dashboard",
        Roles.Doctor => "/doctor/dashboard",
        Roles.Receptionist => "/reception/dashboard",
        Roles.Patient => "/patient/dashboard",
        _ => "/"
    };
}
