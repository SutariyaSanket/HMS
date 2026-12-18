using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Admin)]
public class UsersController : ControllerBase
{
    private readonly UserService _userService;

    public UsersController(UserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null)
    {
        var result = await _userService.ListAsync(
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize),
            search);

        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateAsync([FromBody] CreateUserRequest request)
    {
        var user = await _userService.CreateAsync(
            request.Email,
            request.Password,
            request.FullName,
            request.Role);

        return Ok(UserService.ToDto(user));
    }

    [HttpPatch("{id}/active")]
    public async Task<ActionResult<UserDto>> SetActiveAsync(
        string id,
        [FromBody] UpdateUserActiveRequest request)
    {
        var user = await _userService.SetActiveAsync(id, request.IsActive);

        return Ok(user);
    }
}
