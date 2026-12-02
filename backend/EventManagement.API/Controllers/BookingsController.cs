using System.Security.Claims;
using EventManagement.Application.DTOs.Bookings;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

/// <summary>
/// Manages event bookings — creating, viewing, and cancelling registrations.
/// Also handles waitlist logic and participant lists per event.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize] // All endpoints in this controller require a valid JWT
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ILogger<BookingsController> _logger;

    public BookingsController(IBookingService bookingService, ILogger<BookingsController> logger)
    {
        _bookingService = bookingService;
        _logger = logger;
    }

    // ─────────────────────────────────────────────────────────────────
    // Helper: extract the current user's Id from the JWT token claims
    // ─────────────────────────────────────────────────────────────────
    private string GetCurrentUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("User identity not found in token.");

    private bool IsElevated() =>
        User.IsInRole(UserRoles.SuperAdmin) || User.IsInRole(UserRoles.EventOrganiser);

    private bool IsSuperAdmin() =>
        User.IsInRole(UserRoles.SuperAdmin);

    // ─────────────────────────────────────────────────────────────────
    // POST /api/bookings
    // Book an event. Available to all authenticated users.
    // Automatically handles: seat confirmation OR waitlist placement.
    // ─────────────────────────────────────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> BookEvent([FromBody] CreateBookingDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = GetCurrentUserId();
        _logger.LogInformation("User {UserId} is attempting to book event {EventId}", userId, dto.EventId);

        var result = await _bookingService.BookEventAsync(dto.EventId, userId);
        return Ok(result);
    }

    // ─────────────────────────────────────────────────────────────────
    // GET /api/bookings/my-bookings
    // Returns all bookings (confirmed, waitlisted, cancelled) for the
    // currently logged-in user.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet("my-bookings")]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyBookings()
    {
        var userId = GetCurrentUserId();
        var bookings = await _bookingService.GetUserBookingsAsync(userId);
        return Ok(bookings);
    }

    // ─────────────────────────────────────────────────────────────────
    // GET /api/bookings/{id}
    // Returns one booking by its ID.
    // A participant can only see their own booking.
    // Organisers/SuperAdmins can see any booking.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBookingById(int id)
    {
        var userId = GetCurrentUserId();
        var elevated = IsElevated();

        var booking = await _bookingService.GetBookingByIdAsync(id, userId, elevated);

        if (booking == null)
            return NotFound(new { message = $"Booking with ID {id} not found." });

        return Ok(booking);
    }

    // ─────────────────────────────────────────────────────────────────
    // DELETE /api/bookings/{id}
    // Cancel a booking.
    // - Participant: can only cancel their own booking.
    // - Organiser/SuperAdmin: can cancel any booking.
    // After cancellation, the first waitlisted participant is auto-promoted.
    // ─────────────────────────────────────────────────────────────────
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> CancelBooking(int id)
    {
        var userId = GetCurrentUserId();
        var elevated = IsElevated();

        _logger.LogInformation("User {UserId} is cancelling booking {BookingId}", userId, id);

        await _bookingService.CancelBookingAsync(id, userId, elevated);
        return Ok(new { message = "Booking cancelled successfully. Any waitlisted participants have been notified." });
    }

    // ─────────────────────────────────────────────────────────────────
    // GET /api/events/{eventId}/bookings
    // Returns all bookings for a specific event.
    // Only accessible by the event's Organiser or a SuperAdmin.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet("/api/events/{eventId:int}/bookings")]
    [HttpGet("events/{eventId:int}")]
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    public async Task<IActionResult> GetEventBookings(int eventId)
    {
        var userId = GetCurrentUserId();
        var superAdmin = IsSuperAdmin();

        var bookings = await _bookingService.GetEventBookingsAsync(eventId, userId, superAdmin);
        return Ok(bookings);
    }
}

