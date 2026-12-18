using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboardService;

    public DashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("summary")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummaryAsync()
    {
        var summary = await _dashboardService.GetSummaryAsync(CurrentUser());

        return Ok(summary);
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
