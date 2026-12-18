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

    public PatientsController(PatientService patientService)
    {
        _patientService = patientService;
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Doctor + "," + Roles.Nurse)]
    public async Task<ActionResult<PagedResult<PatientDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null)
    {
        var result = await _patientService.ListAsync(
            CurrentUser(),
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize),
            search);

        return Ok(result);
    }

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
        var patient = await _patientService.GetByIdAsync(CurrentUser(), id);

        return Ok(patient);
    }

    [HttpGet("lookup")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Doctor + "," + Roles.Nurse)]
    public async Task<ActionResult<PatientDto>> LookupByPhoneAsync([FromQuery] string phone)
    {
        var patient = await _patientService.FindByPhoneAsync(phone);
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

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
