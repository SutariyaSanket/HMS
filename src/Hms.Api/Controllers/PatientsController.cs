using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patientService;
    private readonly IDoctorRepository _doctors;
    private readonly IAppointmentRepository _appointments;

    public PatientsController(PatientService patientService, IDoctorRepository doctors, IAppointmentRepository appointments)
    {
        _patientService = patientService;
        _doctors = doctors;
        _appointments = appointments;
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Doctor + "," + Roles.Nurse)]
    public async Task<ActionResult<PagedResult<PatientDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null)
    {
        if (User.IsInRole(Roles.Doctor))
            return Ok(await _patientService.AssignedAsync(await DoctorIdAsync(), search,
                Paging.NormalizePage(page), Paging.NormalizePageSize(pageSize)));
        var result = await _patientService.ListAsync(
            CurrentUser(),
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize),
            search);

        return Ok(result);
    }

    [HttpPost("{id}/registration-code")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public Task<object> RegistrationCode(string id, VerificationRequest request, [FromServices] PatientLinkService links)
        => links.IssueAsync(id, request);

    [HttpGet("me/visits")]
    [Authorize(Roles = Roles.Patient)]
    public async Task<IActionResult> Visits([FromServices] PatientVisitService visits)
    {
        var patient = await _patientService.GetOwnAsync(CurrentUser());
        return Ok(await visits.ReadAsync(patient.Id));
    }

    [HttpPatch("me")]
    [Authorize(Roles = Roles.Patient)]
    public Task<PatientDto> Contact(ContactRequest request) => _patientService.ContactAsync(CurrentUser(), request);

    [HttpGet("me")]
    [Authorize(Roles = Roles.Patient)]
    public async Task<ActionResult<PatientDto>> GetOwnAsync()
    {
        var patient = await _patientService.GetOwnAsync(CurrentUser());

        return Ok(patient);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<PatientDto>> GetByIdAsync(string id)
    {
        await CheckDoctorAsync(id);
        var patient = await _patientService.GetByIdAsync(CurrentUser(), id);

        return Ok(patient);
    }

    [HttpGet("lookup")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Doctor + "," + Roles.Nurse)]
    public async Task<ActionResult<PatientDto>> LookupByPhoneAsync([FromQuery] string phone)
    {
        var patient = await _patientService.FindByPhoneAsync(phone);
        if (patient != null) await CheckDoctorAsync(patient.Id);
        return patient is null ? NotFound() : Ok(patient);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<ActionResult<PatientDto>> CreateAsync([FromBody] CreatePatientRequest request)
    {
        var patient = await _patientService.CreateAsync(CurrentUser(), request);

        return StatusCode(201, patient);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<PatientDto>> UpdateAsync(
        string id,
        [FromBody] UpdatePatientRequest request)
    {
        var patient = await _patientService.UpdateAsync(CurrentUser(), id, request);

        return Ok(patient);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await _patientService.DeleteAsync(CurrentUser(), id);

        return NoContent();
    }

    private async Task<string> DoctorIdAsync() =>
        (await _doctors.FindByUserIdAsync(CurrentUser().UserId!))?.Id
        ?? throw Middleware.ApiException.Forbidden("Doctor profile required.");

    private async Task CheckDoctorAsync(string id)
    {
        if (User.IsInRole(Roles.Doctor) &&
            !await _appointments.HasScheduledOrCompletedAppointmentAsync(await DoctorIdAsync(), id))
            throw Middleware.ApiException.Forbidden("No care relationship.");
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
