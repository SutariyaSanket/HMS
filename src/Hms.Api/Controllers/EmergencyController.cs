using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/emergency-requests")]
[Authorize(Roles = Roles.Patient + "," + Roles.Receptionist + "," + Roles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EmergencyController(EmergencyService service, IPatientRepository patients) : ControllerBase
{
    private CurrentUser Actor => new(User.FindFirstValue(ClaimTypes.NameIdentifier), User.FindFirstValue(ClaimTypes.Role));

    [HttpGet]
    public Task<List<EmergencyDto>> List() => service.ListAsync(Actor);

    [HttpPost]
    public Task<EmergencyDto> Submit(EmergencySubmission input) => service.SubmitAsync(Actor, input);

    [HttpPost("lookup")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin)]
    public async Task<IActionResult> Lookup(EmergencyLookup input)
    {
        // Keep phone numbers, names and UHIDs out of request URLs.
        var query = input.Search.Trim();
        if (query.Length < 2) throw ApiException.Validation("Enter at least two characters.");
        var matches = await patients.ListAsync(query, 0, 10);
        return Ok(matches.Select(p => new { p.Id, p.FullName, p.UHID, p.Phone }));
    }

    [HttpPost("{id}")]
    [Authorize(Roles = Roles.Receptionist + "," + Roles.Admin)]
    public Task<EmergencyDto> Update(string id, EmergencyUpdate input) => service.UpdateAsync(Actor, id, input);
}
