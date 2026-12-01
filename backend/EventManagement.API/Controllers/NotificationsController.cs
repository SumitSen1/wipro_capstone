using EventManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace EventManagement.API.Controllers;

/// <summary>
/// Provides in-app notifications for the currently logged-in user.
/// Notifications are created automatically by the booking engine
/// (booking confirmed, cancelled, waitlist promoted, etc.)
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize] // All endpoints require a valid JWT
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(
        INotificationService notificationService,
        ILogger<NotificationsController> logger)
    {
        _notificationService = notificationService;
        _logger = logger;
    }

    // ─────────────────────────────────────────────────────────────────
    // Helper: extract the current user's Id from JWT claims
    // ─────────────────────────────────────────────────────────────────
    private string GetCurrentUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("User identity not found in token.");

    // ─────────────────────────────────────────────────────────────────
    // GET /api/notifications
    // Returns all notifications for the currently logged-in user,
    // ordered newest first.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> GetMyNotifications()
    {
        var userId = GetCurrentUserId();
        var notifications = await _notificationService.GetUserNotificationsAsync(userId);
        return Ok(notifications);
    }

    // ─────────────────────────────────────────────────────────────────
    // GET /api/notifications/unread-count
    // Returns how many unread notifications the user has.
    // Used by the UI to display a badge on the notification bell icon.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = GetCurrentUserId();
        var count = await _notificationService.GetUnreadCountAsync(userId);
        return Ok(new { unreadCount = count });
    }

    // ─────────────────────────────────────────────────────────────────
    // PATCH /api/notifications/{id}/read
    // Marks a single notification as read.
    // The user can only mark their own notifications.
    // ─────────────────────────────────────────────────────────────────
    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var userId = GetCurrentUserId();
        var success = await _notificationService.MarkAsReadAsync(id, userId);

        if (!success)
            return NotFound(new { message = $"Notification {id} not found or does not belong to you." });

        return Ok(new { message = "Notification marked as read." });
    }

    // ─────────────────────────────────────────────────────────────────
    // PATCH /api/notifications/read-all
    // Marks ALL notifications for the current user as read.
    // Used for the "Mark all as read" button in the notifications panel.
    // ─────────────────────────────────────────────────────────────────
    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var userId = GetCurrentUserId();
        await _notificationService.MarkAllAsReadAsync(userId);
        return Ok(new { message = "All notifications marked as read." });
    }
}

