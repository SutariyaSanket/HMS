using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/doctors")]
public class DoctorsController : ControllerBase
{
    private readonly DoctorService _doctorService;
    private readonly SchedulingService _schedulingService;

    public DoctorsController(DoctorService doctorService, SchedulingService schedulingService)
    {
        _doctorService = doctorService;
        _schedulingService = schedulingService;
    }

    [HttpGet]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<PagedResult<DoctorDto>>> ListAsync(
        [FromQuery] string? departmentId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null)
    {
        var result = await _doctorService.ListAsync(
            departmentId,
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize),
            search);

        return Ok(result);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<DoctorDto>> GetByIdAsync(string id)
    {
        var doctor = await _doctorService.GetByIdAsync(id);

        return Ok(doctor);
    }

    [HttpGet("{id}/slots")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<List<SlotDto>>> GetSlotsAsync(
        string id,
        [FromQuery] string? date)
    {
        var slots = await _doctorService.GetSlotsAsync(id, date);

        return Ok(slots);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DoctorDto>> CreateAsync([FromBody] CreateDoctorRequest request)
    {
        var doctor = await _doctorService.CreateAsync(CurrentUser(), request);

        return StatusCode(201, doctor);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DoctorDto>> UpdateAsync(
        string id,
        [FromBody] UpdateDoctorRequest request)
    {
        var doctor = await _doctorService.UpdateAsync(CurrentUser(), id, request);

        return Ok(doctor);
    }

    [HttpGet("{id}/schedule")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<List<DoctorScheduleDto>>> GetScheduleAsync(string id)
    {
        return Ok(await _schedulingService.GetDoctorScheduleAsync(id));
    }

    [HttpPut("{id}/schedule")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<List<DoctorScheduleDto>>> UpdateScheduleAsync(
        string id,
        [FromBody] List<DoctorScheduleDto> request)
    {
        var schedule = await _schedulingService.UpdateDoctorScheduleAsync(CurrentUser(), id, request);

        return Ok(schedule);
    }

    [HttpPost("{id}/leave")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<object>> SetLeaveAsync(string id, [FromBody] DoctorLeaveRequest request)
    {
        return Ok(await _schedulingService.SetDoctorLeaveAsync(CurrentUser(), id, request));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await _doctorService.DeactivateAsync(CurrentUser(), id);

        return NoContent();
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
