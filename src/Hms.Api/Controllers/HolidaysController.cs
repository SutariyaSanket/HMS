using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/holidays")]
[Authorize(Roles = Roles.All)]
public class HolidaysController : ControllerBase
{
    private readonly SchedulingService _schedulingService;

    public HolidaysController(SchedulingService schedulingService)
    {
        _schedulingService = schedulingService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<HolidayDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        return Ok(await _schedulingService.ListHolidaysAsync(
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize)));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<HolidayDto>> CreateAsync([FromBody] HolidayRequest request)
    {
        return StatusCode(201, await _schedulingService.CreateHolidayAsync(CurrentUser(), request));
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<HolidayDto>> UpdateAsync(string id, [FromBody] HolidayRequest request)
    {
        return Ok(await _schedulingService.UpdateHolidayAsync(CurrentUser(), id, request));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await _schedulingService.DeleteHolidayAsync(CurrentUser(), id);
        return NoContent();
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
