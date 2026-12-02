using EventManagement.Application.DTOs.Notifications;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationDto> CreateNotificationAsync(
        string userId,
        string message,
        NotificationType type = NotificationType.General,
        int? eventId = null);
    Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(string userId);
    Task<bool> MarkAsReadAsync(int notificationId, string userId);
    Task<bool> MarkAllAsReadAsync(string userId);
    Task<int> GetUnreadCountAsync(string userId);
    Task<int> CreateUpcomingEventRemindersAsync(DateTime currentTimeUtc);
}
