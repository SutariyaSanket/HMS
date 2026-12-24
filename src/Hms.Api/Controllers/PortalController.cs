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
    private sealed record PortalDefinition(
        string Slug,
        string Role,
        string Title,
        string Icon,
        string Accent,
        string DashboardPath,
        bool ShowRegisterLink);

    private static readonly Dictionary<string, PortalDefinition> Portals =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["admin"] = new(
                "admin",
                Roles.Admin,
                "Admin Login",
                "shield",
                "#1b361e",
                "/admin/dashboard",
                false),
            ["doctor"] = new(
                "doctor",
                Roles.Doctor,
                "Doctor Login",
                "doctor",
                "#2f6dc0",
                "/doctor/dashboard",
                false),
            ["reception"] = new(
                "reception",
                Roles.Receptionist,
                "Receptionist Login",
                "reception",
                "#b36b00",
                "/reception/dashboard",
                false),
            ["patient"] = new(
                "patient",
                Roles.Patient,
                "Patient Login",
                "patient",
                "#56703a",
                "/patient/dashboard",
                true)
        };

    private readonly AuthService _authService;

    public PortalController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpGet("/{portal}/login")]
    public IActionResult Login(string portal)
    {
        if (!Portals.TryGetValue(portal, out var definition))
        {
            return NotFound();
        }

        return View("Login", BuildLoginModel(definition));
    }

    [HttpPost("/auth/login/{portal}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginAsync(
        string portal,
        [FromForm] string? email,
        [FromForm] string? password)
    {
        if (!Portals.TryGetValue(portal, out var definition))
        {
            return NotFound();
        }

        var normalizedEmail = email?.Trim() ?? string.Empty;
        var (user, errorMessage) = await _authService.AuthenticateForPortalAsync(
            normalizedEmail,
            password ?? string.Empty,
            definition.Role);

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

        return LocalRedirect(definition.DashboardPath);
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

    private IActionResult DashboardView(string role)
    {
        var model = new PortalDashboardViewModel
        {
            FullName = User.Identity?.Name ?? "User",
            Role = role
        };

        return View("Dashboard", model);
    }

    private static RoleLoginViewModel BuildLoginModel(PortalDefinition definition) => new()
    {
        Role = definition.Role,
        Title = definition.Title,
        Subtitle = "Enter your credentials to continue.",
        Icon = definition.Icon,
        Accent = definition.Accent,
        FormAction = $"/auth/login/{definition.Slug}",
        ShowRegisterLink = definition.ShowRegisterLink
    };
}
