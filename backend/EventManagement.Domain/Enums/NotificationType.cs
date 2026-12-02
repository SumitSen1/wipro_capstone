namespace EventManagement.Domain.Enums;

public enum NotificationType
{
    General = 0,
    BookingConfirmed = 1,
    BookingCancelled = 2,
    WaitlistPromoted = 3,
    EventReminder24Hours = 4,
    EventReminder1Hour = 5,
    EventCancelled = 6,
    WaitlistJoined = 7,
    EventAtCapacity = 8
}
