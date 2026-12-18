using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api")]
public class MedicalRecordsController : ControllerBase
{
    private readonly MedicalRecordService _medicalRecordService;

    public MedicalRecordsController(MedicalRecordService medicalRecordService)
    {
        _medicalRecordService = medicalRecordService;
    }

    [HttpGet("patients/{id}/records")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient + "," + Roles.Nurse)]
    public async Task<ActionResult<PagedResult<MedicalRecordDto>>> ListRecordsAsync(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _medicalRecordService.ListRecordsAsync(
            CurrentUser(),
            id,
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize));

        return Ok(result);
    }

    [HttpPost("records")]
    [Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<MedicalRecordDto>> CreateRecordAsync(
        [FromBody] CreateMedicalRecordRequest request)
    {
        var record = await _medicalRecordService.CreateRecordAsync(CurrentUser(), request);

        return Ok(record);
    }

    [HttpGet("patients/{id}/prescriptions")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient + "," + Roles.Nurse)]
    public async Task<ActionResult<PagedResult<PrescriptionDto>>> ListPrescriptionsAsync(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _medicalRecordService.ListPrescriptionsAsync(
            CurrentUser(),
            id,
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize));

        return Ok(result);
    }

    [HttpPost("prescriptions")]
    [Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<PrescriptionDto>> CreatePrescriptionAsync(
        [FromBody] CreatePrescriptionRequest request)
    {
        var prescription = await _medicalRecordService.CreatePrescriptionAsync(
            CurrentUser(),
            request);

        return Ok(prescription);
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
