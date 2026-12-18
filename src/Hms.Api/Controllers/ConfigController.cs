using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/config")]
[Authorize(Roles = Roles.All)]
public class ConfigController : ControllerBase
{
    private readonly ClinicSettings _clinicSettings;

    public ConfigController(IOptions<ClinicSettings> clinicSettings)
    {
        _clinicSettings = clinicSettings.Value;
    }

    [HttpGet("clinic")]
    public ActionResult<ClinicConfigDto> GetClinic()
    {
        return Ok(new ClinicConfigDto { TimeZone = _clinicSettings.TimeZone });
    }
}
