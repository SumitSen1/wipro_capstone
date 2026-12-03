using System.Security.Claims;
using EventManagement.Application.DTOs.Bookings;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ILogger<BookingsController> _logger;

    public BookingsController(IBookingService bookingService, ILogger<BookingsController> logger)
    {
        _bookingService = bookingService;
        _logger = logger;
    }

    private string? GetCurrentUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

    private bool IsElevated() =>
        User.IsInRole(UserRoles.SuperAdmin) || User.IsInRole(UserRoles.EventOrganiser);

    [Authorize(Roles = UserRoles.Participant)]
    [HttpPost]
    public async Task<IActionResult> CreateBooking([FromBody] CreateBookingDto dto)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }
        _logger.LogInformation("User {UserId} is attempting to book event {EventId}", userId, dto.EventId);
        var result = await _bookingService.BookEventAsync(dto.EventId, userId);
        return Ok(result);
    }

    [Authorize(Roles = UserRoles.Participant)]
    [HttpGet("mine")]
    [HttpGet("my-bookings")]
    public async Task<IActionResult> GetBookingHistory()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var bookings = await _bookingService.GetUserBookingsAsync(userId);
        return Ok(bookings);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBookingById(int id)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var booking = await _bookingService.GetBookingByIdAsync(id, userId, IsElevated());
        return booking is null
            ? NotFound(new { message = $"Booking with ID {id} not found." })
            : Ok(booking);
    }

    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpGet("events/{eventId:int}")]
    [HttpGet("/api/events/{eventId:int}/bookings")]
    public async Task<IActionResult> GetEventBookings(int eventId)
    {
        var userId = GetCurrentUserId();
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
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "User identifier not found in token." });
        }

        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);
        _logger.LogInformation("User {UserId} is cancelling booking {BookingId}", userId, id);
        await _bookingService.CancelBookingAsync(id, userId, isSuperAdmin);
        return Ok(new { message = "Booking cancelled successfully." });
    }
}
