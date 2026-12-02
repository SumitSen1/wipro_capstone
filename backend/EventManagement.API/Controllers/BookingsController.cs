using System.Security.Claims;
using EventManagement.Application.DTOs.Bookings;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [Authorize(Roles = UserRoles.Participant)]
    [HttpPost]
    public async Task<IActionResult> CreateBooking([FromBody] CreateBookingDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var result = await _bookingService.BookEventAsync(dto.EventId, userId);
        return Ok(result);
    }

    [Authorize(Roles = UserRoles.Participant)]
    [HttpGet("mine")]
    public async Task<IActionResult> GetBookingHistory()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var bookings = await _bookingService.GetUserBookingsAsync(userId);
        return Ok(bookings);
    }

    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpGet("events/{eventId:int}")]
    public async Task<IActionResult> GetEventBookings(int eventId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var bookings = await _bookingService.GetEventBookingsAsync(
            eventId,
            userId,
            User.IsInRole(UserRoles.SuperAdmin));
        return Ok(bookings);
    }

    [Authorize(Roles = $"{UserRoles.Participant},{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> CancelBooking(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);
        await _bookingService.CancelBookingAsync(id, userId, isSuperAdmin);
        return Ok(new { message = "Booking cancelled successfully." });
    }
}
