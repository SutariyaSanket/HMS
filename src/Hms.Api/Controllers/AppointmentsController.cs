using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Middleware;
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
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? needsReschedule = null)
    {
        var result = await _appointmentService.ListAsync(
            CurrentUser(),
            doctorId,
            patientId,
            date,
            status,
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize), search, needsReschedule);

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
        var queue = await _appointmentService.GetQueueAsync(CurrentUser());
        // Nurses use the same list to find scheduled arrivals for check-in.
        if (!User.IsInRole(Roles.Doctor)) return Ok(queue);
        return Ok(queue.Where(x => x.Status is AppointmentStatuses.CheckedIn or AppointmentStatuses.InConsultation));
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Nurse + "," + Roles.Patient)]
    public async Task<ActionResult<AppointmentDto>> GetByIdAsync(string id)
    {
        var appointment = await _appointmentService.GetByIdAsync(CurrentUser(), id);

        return Ok(appointment);
    }

    [HttpGet("{id}/slip")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Nurse + "," + Roles.Patient)]
    public async Task<IActionResult> Slip(string id, [FromServices] SlotService slots)
    {
        var a = await _appointmentService.GetByIdAsync(CurrentUser(), id);
        var text = $"Sanjivani Hospital | Booking {a.Id}\n{a.PatientName} ({a.PatientUhid})\n" +
                   $"{a.DoctorName} | {slots.ClinicTime(a.StartTime)}\nToken {a.TokenNumber} | {a.Status}\nFee INR {a.Fee:F2}";
        return File(System.Text.Encoding.UTF8.GetBytes(text), "text/plain; charset=utf-8", $"booking-{a.Id}.txt");
    }

    [HttpPost]
    [Authorize(Roles = Roles.Patient + "," + Roles.Receptionist + "," + Roles.Admin)]
    public async Task<ActionResult<AppointmentDto>> CreateAsync(
        [FromBody] CreateAppointmentRequest request)
    {
        if (request.Type?.Trim() == AppointmentTypes.FollowUp && string.IsNullOrWhiteSpace(request.FollowUpOfId)
            && User.IsInRole(Roles.Patient))
            throw ApiException.Validation("Select the completed visit for follow-up.");
        var appointment = await _appointmentService.CreateAsync(CurrentUser(), request);

        return StatusCode(201, appointment);
    }

    [HttpPatch("{id}/status")]
    [Authorize(Roles = Roles.Doctor + "," + Roles.Receptionist + "," + Roles.Admin + "," + Roles.Nurse)]
    public async Task<ActionResult<AppointmentDto>> UpdateStatusAsync(
        string id,
        [FromBody] UpdateAppointmentStatusRequest request, [FromServices] IMedicalRecordRepository records)
    {
        var status = request.Status.Trim();
        if (status == AppointmentStatuses.CheckedIn)
            return Ok(await _appointmentService.CheckInAsync(CurrentUser(), id));
        if (status is AppointmentStatuses.InConsultation or AppointmentStatuses.Completed && !User.IsInRole(Roles.Doctor))
            throw ApiException.Forbidden("Only the assigned doctor can start or finish care.");
        if (status == AppointmentStatuses.Completed && !await records.ExistsByAppointmentIdAsync(id))
            throw ApiException.Conflict("Sign the consultation to complete the visit.");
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

    [HttpGet("{id}/reschedule-slots")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin + "," + Roles.Patient)]
    public async Task<ActionResult<List<SlotDto>>> RescheduleSlotsAsync(
        string id, [FromQuery] string? date, [FromServices] DoctorService doctors)
    {
        var visit = await _appointmentService.GetByIdAsync(CurrentUser(), id);
        if (visit.Status is not (AppointmentStatuses.Scheduled or AppointmentStatuses.Rescheduled)
            && !(visit.Status == AppointmentStatuses.CheckedIn && visit.NeedsReschedule))
            throw ApiException.Conflict("This visit cannot be rescheduled.");

        return Ok(await doctors.GetSlotsAsync(visit.DoctorId, date, visit.Id));
    }

    [Authorize(Roles = Roles.Patient)]
    [HttpPut("{id}/earlier")]
    public async Task<IActionResult> EarlierPreference(string id, [FromBody] EarlierPreference input,
        [FromServices] EarlierSlotService offers)
    {
        await offers.SetAsync(CurrentUser(), id, input.Enabled);
        return NoContent();
    }

    [Authorize(Roles = Roles.Patient)]
    [HttpPost("{id}/earlier/accept")]
    public async Task<IActionResult> AcceptEarlier(string id, [FromBody] AcceptEarlierRequest input,
        [FromServices] EarlierSlotService offers) =>
        Ok(await offers.AcceptAsync(CurrentUser(), id, input.Key));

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
