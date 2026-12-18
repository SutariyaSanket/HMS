using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/departments")]
public class DepartmentsController : ControllerBase
{
    private readonly DepartmentService _departmentService;

    public DepartmentsController(DepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    [HttpGet]
    [Authorize(Roles = Roles.All)]
    public async Task<ActionResult<PagedResult<DepartmentDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null)
    {
        var result = await _departmentService.ListAsync(
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize),
            search);

        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DepartmentDto>> CreateAsync(
        [FromBody] CreateDepartmentRequest request)
    {
        var department = await _departmentService.CreateAsync(request);

        return StatusCode(201, department);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DepartmentDto>> UpdateAsync(
        string id,
        [FromBody] UpdateDepartmentRequest request)
    {
        var department = await _departmentService.UpdateAsync(id, request);

        return Ok(department);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await _departmentService.DeleteAsync(id);

        return NoContent();
    }
}
