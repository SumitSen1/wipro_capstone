using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Event
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string OrganiserId { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Concurrency token for safe atomic seat allocation under race conditions
    [Timestamp]
    public byte[]? RowVersion { get; set; }

    // Navigation properties
    public virtual Category? Category { get; set; }
    public virtual ApplicationUser? Organiser { get; set; }
    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
