using EventManagement.Application.DTOs.Notifications;

namespace EventManagement.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationDto> CreateNotificationAsync(string userId, string message);
    Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(string userId);
    Task<bool> MarkAsReadAsync(int notificationId, string userId);
    Task<bool> MarkAllAsReadAsync(string userId);
    Task<int> GetUnreadCountAsync(string userId);
}
