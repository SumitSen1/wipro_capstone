using EventManagement.Application.DTOs.Notifications;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _context;

    public NotificationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<NotificationDto> CreateNotificationAsync(
        string userId,
        string message,
        NotificationType type = NotificationType.General,
        int? eventId = null)
    {
        var notification = new Notification
        {
            UserId = userId,
            EventId = eventId,
            Type = type,
            Message = message,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        return ToDto(notification);
    }

    public async Task<int> CreateUpcomingEventRemindersAsync(DateTime currentTimeUtc)
    {
        var dueBookings = await _context.Bookings
            .AsNoTracking()
            .Where(b => b.Status == BookingStatus.Confirmed
                && b.Event != null
                && b.Event.Status == EventStatus.Published
                && b.Event.StartDate > currentTimeUtc
                && b.Event.StartDate <= currentTimeUtc.AddHours(24))
            .Select(b => new
            {
                b.UserId,
                b.EventId,
                EventTitle = b.Event!.Title,
                EventStartDate = b.Event.StartDate,
                EventLocation = b.Event.Location
            })
            .ToListAsync();

        if (dueBookings.Count == 0)
        {
            return 0;
        }

        var candidates = dueBookings.Select(b => new
        {
            b.UserId,
            b.EventId,
            b.EventTitle,
            b.EventStartDate,
            b.EventLocation,
            Type = b.EventStartDate <= currentTimeUtc.AddHours(1)
                ? NotificationType.EventReminder1Hour
                : NotificationType.EventReminder24Hours
        }).ToList();

        var eventIds = candidates.Select(c => c.EventId).Distinct().ToArray();
        var userIds = candidates.Select(c => c.UserId).Distinct().ToArray();
        var existing = await _context.Notifications
            .Where(n => n.EventId.HasValue
                && eventIds.Contains(n.EventId.Value)
                && userIds.Contains(n.UserId)
                && (n.Type == NotificationType.EventReminder24Hours
                    || n.Type == NotificationType.EventReminder1Hour))
            .Select(n => new { n.UserId, EventId = n.EventId!.Value, n.Type })
            .ToListAsync();
        var existingKeys = existing
            .Select(n => (n.UserId, n.EventId, n.Type))
            .ToHashSet();

        var notifications = candidates
            .Where(c => !existingKeys.Contains((c.UserId, c.EventId, c.Type)))
            .Select(c => new Notification
            {
                UserId = c.UserId,
                EventId = c.EventId,
                Type = c.Type,
                Message = $"Reminder: '{c.EventTitle}' starts at {c.EventStartDate:f}. Location: {c.EventLocation}.",
                IsRead = false,
                CreatedAt = currentTimeUtc
            })
            .ToList();

        if (notifications.Count == 0)
        {
            return 0;
        }

        _context.Notifications.AddRange(notifications);
        await _context.SaveChangesAsync();
        return notifications.Count;
    }

    public async Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(string userId)
    {
        return await _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                UserId = n.UserId,
                EventId = n.EventId,
                Type = n.Type,
                Message = n.Message,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<bool> MarkAsReadAsync(int notificationId, string userId)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);

        if (notification == null)
        {
            return false;
        }

        notification.IsRead = true;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> MarkAllAsReadAsync(string userId)
    {
        var unreadNotifications = await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync();

        if (!unreadNotifications.Any())
        {
            return true;
        }

        foreach (var notification in unreadNotifications)
        {
            notification.IsRead = true;
        }

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<int> GetUnreadCountAsync(string userId)
    {
        return await _context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead);
    }

    private static NotificationDto ToDto(Notification notification) =>
        new()
        {
            Id = notification.Id,
            UserId = notification.UserId,
            EventId = notification.EventId,
            Type = notification.Type,
            Message = notification.Message,
            IsRead = notification.IsRead,
            CreatedAt = notification.CreatedAt
        };
}
