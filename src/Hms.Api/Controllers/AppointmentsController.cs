using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public class AppointmentsController : ControllerBase
{
    private readonly AppointmentService _appointmentService;

    public AppointmentsController(AppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Nurse + "," + Roles.Patient)]
    public async Task<ActionResult<PagedResult<AppointmentDto>>> ListAsync(
        [FromQuery] string? doctorId = null,
        [FromQuery] string? patientId = null,
        [FromQuery] string? date = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _appointmentService.ListAsync(
            CurrentUser(),
            doctorId,
            patientId,
            date,
            status,
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize));

        return Ok(result);
    }

    [HttpPost("walk-in")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> CreateWalkInAsync(
        [FromBody] WalkInAppointmentRequest request)
    {
        var appointment = await _appointmentService.CreateWalkInAsync(CurrentUser(), request);

        return StatusCode(201, appointment);
    }

    [HttpGet("schedule")]
    [Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<List<AppointmentDto>>> ScheduleAsync()
    {
        var appointments = await _appointmentService.GetScheduleAsync(CurrentUser());

        return Ok(appointments);
    }

    [HttpGet("queue")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Nurse)]
    public async Task<ActionResult<List<AppointmentDto>>> QueueAsync()
    {
        return Ok(await _appointmentService.GetQueueAsync(CurrentUser()));
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Nurse + "," + Roles.Patient)]
    public async Task<ActionResult<AppointmentDto>> GetByIdAsync(string id)
    {
        var appointment = await _appointmentService.GetByIdAsync(CurrentUser(), id);

        return Ok(appointment);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Patient + "," + Roles.Receptionist + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> CreateAsync(
        [FromBody] CreateAppointmentRequest request)
    {
        var appointment = await _appointmentService.CreateAsync(CurrentUser(), request);

        return StatusCode(201, appointment);
    }

    [HttpPatch("{id}/status")]
    [Authorize(Roles = Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Admin + "," + Roles.Nurse)]
    public async Task<ActionResult<AppointmentDto>> UpdateStatusAsync(
        string id,
        [FromBody] UpdateAppointmentStatusRequest request)
    {
        var appointment = await _appointmentService.UpdateStatusAsync(
            CurrentUser(),
            id,
            request);

        return Ok(appointment);
    }

    [HttpPost("{id}/checkin")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Nurse + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> CheckInAsync(string id)
    {
        return Ok(await _appointmentService.CheckInAsync(CurrentUser(), id));
    }

    [HttpPost("{id}/vitals")]
    [Authorize(Roles = Roles.Nurse + "," + Roles.Doctor + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> RecordVitalsAsync(
        string id,
        [FromBody] VitalsDto vitals)
    {
        return Ok(await _appointmentService.RecordVitalsAsync(CurrentUser(), id, vitals));
    }

    [HttpPost("call-next")]
    [Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<AppointmentDto>> CallNextAsync()
    {
        return Ok(await _appointmentService.CallNextAsync(CurrentUser()));
    }

    [HttpPatch("{id}/payment")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> RecordPaymentAsync(
        string id,
        [FromBody] AppointmentPaymentRequest request)
    {
        return Ok(await _appointmentService.RecordPaymentAsync(CurrentUser(), id, request));
    }

    [HttpPatch("{id}/reschedule")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin + "," + Roles.Patient)]
    public async Task<ActionResult<AppointmentDto>> RescheduleAsync(
        string id,
        [FromBody] RescheduleAppointmentRequest request)
    {
        var appointment = await _appointmentService.RescheduleAsync(
            CurrentUser(),
            id,
            request);

        return Ok(appointment);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin + "," + Roles.Patient)]
    public async Task<IActionResult> CancelAsync(string id, [FromQuery] string? reason = null)
    {
        await _appointmentService.CancelAsync(CurrentUser(), id, reason);

        return NoContent();
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
