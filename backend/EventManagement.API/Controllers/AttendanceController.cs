using System.Security.Claims;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Authorize]
[Route("api/attendance")]
public class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;

    public AttendanceController(IAttendanceService attendanceService)
    {
        _attendanceService = attendanceService;
    }

    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpPut("events/{eventId:int}/bookings/{bookingId:int}")]
    public async Task<IActionResult> MarkAttendance(
        int eventId,
        int bookingId,
        [FromBody] MarkAttendanceDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var result = await _attendanceService.MarkAttendanceAsync(
            eventId,
            bookingId,
            userId,
            User.IsInRole(UserRoles.SuperAdmin),
            dto.IsPresent);

        return Ok(result);
    }

    [Authorize(Roles = UserRoles.Participant)]
    [HttpGet("mine")]
    public async Task<IActionResult> GetParticipantHistory()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        return Ok(await _attendanceService.GetParticipantHistoryAsync(userId));
    }

    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpGet("events/{eventId:int}/report")]
    public async Task<IActionResult> GetEventReport(int eventId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var report = await _attendanceService.GetEventReportAsync(
            eventId,
            userId,
            User.IsInRole(UserRoles.SuperAdmin));
        return Ok(report);
    }
}
