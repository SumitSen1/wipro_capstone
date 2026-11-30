using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Booking
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int EventId { get; set; }
    public DateTime BookingDate { get; set; } = DateTime.UtcNow;
    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

    // Navigation properties
    public virtual ApplicationUser? User { get; set; }
    public virtual Event? Event { get; set; }
    public virtual Attendance? Attendance { get; set; }
}
