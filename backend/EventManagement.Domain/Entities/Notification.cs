using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int? EventId { get; set; }
    public NotificationType Type { get; set; } = NotificationType.General;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public virtual ApplicationUser? User { get; set; }
}
    