namespace EventManagement.Domain.Entities;

public class Attendance
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public bool IsPresent { get; set; } = false;
    public DateTime? MarkedAt { get; set; }

    // Navigation property
    public virtual Booking? Booking { get; set; }
}
