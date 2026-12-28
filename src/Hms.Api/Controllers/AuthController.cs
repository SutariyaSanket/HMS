using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly UserService _userService;

    public AuthController(AuthService authService, UserService userService)
    {
        _authService = authService;
        _userService = userService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> RegisterAsync([FromBody] RegisterRequest request)
    {
        var response = await _authService.RegisterAsync(request);

        HttpContext.Items["actorId"] = response.User.Id;
        return Ok(response);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> LoginAsync([FromBody] LoginRequest request)
    {
        var response = await _authService.LoginAsync(request);

        HttpContext.Items["actorId"] = response.User.Id;
        return Ok(response);
    }

    // Anonymous visitors to the public site need no login challenge.
    [HttpGet("session")]
    [AllowAnonymous]
    public async Task<ActionResult<UserSummaryDto>> SessionAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return NoContent();
        return await MeAsync();
    }

    [HttpGet("csrf")]
    [Authorize]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery) =>
        Ok(new { requestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> LogoutAsync([FromServices] SessionService sessions)
    {
        await sessions.RevokeAsync(User);
        if (!Request.Headers.ContainsKey("Authorization"))
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<UserSummaryDto>> MeAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        var user = await _userService.FindByIdAsync(userId);

        if (user is null || !user.IsActive)
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        return Ok(AuthService.ToSummary(user));
    }
}
