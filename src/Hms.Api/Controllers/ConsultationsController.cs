using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api")]
public class ConsultationsController(ConsultationService service) : ControllerBase
{
    private CurrentUser Actor => new(User.FindFirstValue(ClaimTypes.NameIdentifier), User.FindFirstValue(ClaimTypes.Role));

    [Authorize(Roles = Roles.Doctor)]
    [HttpGet("appointments/{id}/consultation")]
    public Task<object> Read(string id) => service.ReadAsync(Actor, id, false);

    [Authorize(Roles = Roles.Patient + "," + Roles.Doctor)]
    [HttpGet("appointments/{id}/summary")]
    public Task<object> Summary(string id) => service.ReadAsync(Actor, id, true);

    [Authorize(Roles = Roles.Doctor)]
    [HttpPut("appointments/{id}/consultation")]
    public Task<object> Save(string id, ConsultationRequest input) => service.SaveAsync(Actor, id, input);

    [Authorize(Roles = Roles.Doctor)]
    [HttpPost("appointments/{id}/consultation/sign")]
    public Task<object> Sign(string id, VersionRequest input) => service.SignAsync(Actor, id, input.Version);

    [Authorize(Roles = Roles.Doctor)]
    [HttpPost("appointments/{id}/consultation/amendments")]
    public Task<object> Amend(string id, AmendmentRequest input) => service.AmendAsync(Actor, id, input);

    [Authorize(Roles = Roles.Patient + "," + Roles.Doctor + "," + Roles.LabTechnician)]
    [HttpGet("patients/{id}/reports")]
    public Task<IEnumerable<object>> Reports(string id) => service.ListReportsAsync(Actor, id);

    [Authorize(Roles = Roles.LabTechnician)]
    [HttpGet("reports/pending")]
    public Task<PagedResult<object>> Pending([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.PendingAsync(Paging.NormalizePage(page), Paging.NormalizePageSize(pageSize));

    [Authorize(Roles = Roles.LabTechnician)]
    [HttpPut("reports/{id}/release")]
    public Task<object> Release(string id, ReleaseRequest input) => service.ReleaseAsync(Actor, id, input.Result);
}
