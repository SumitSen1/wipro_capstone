using System.Security.Claims;
using EventManagement.Application.DTOs.Administration;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.SuperAdmin)]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IUserAdministrationService _userAdministrationService;

    public AdminController(IUserAdministrationService userAdministrationService)
    {
        _userAdministrationService = userAdministrationService;
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] UserQueryParameters parameters)
    {
        var users = await _userAdministrationService.GetUsersAsync(parameters);
        return Ok(users);
    }

    [HttpPatch("users/{userId}/status")]
    public async Task<IActionResult> UpdateUserStatus(string userId, [FromBody] UpdateUserStatusDto dto)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(adminId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var user = await _userAdministrationService.UpdateUserStatusAsync(userId, adminId, dto.IsActive!.Value);
        return Ok(user);
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles()
    {
        return Ok(await _userAdministrationService.GetRolesAsync());
    }

    [HttpPut("users/{userId}/roles")]
    public async Task<IActionResult> UpdateUserRoles(string userId, [FromBody] UpdateUserRolesDto dto)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(adminId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var user = await _userAdministrationService.UpdateUserRolesAsync(userId, adminId, dto.Roles);
        return Ok(user);
    }
}
