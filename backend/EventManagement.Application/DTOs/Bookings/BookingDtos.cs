using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Bookings;

public class CreateBookingDto
{
    [Range(1, int.MaxValue, ErrorMessage = "A valid event ID is required.")]
    public int EventId { get; set; }
}

public class BookingDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public string EventCategoryName { get; set; } = string.Empty;
    public DateTime EventStartDate { get; set; }
    public DateTime EventEndDate { get; set; }
    public string EventLocation { get; set; } = string.Empty;
    public DateTime BookingDate { get; set; }
    public BookingStatus Status { get; set; }
    public string StatusName => Status.ToString();
    public bool? IsPresent { get; set; }
    public DateTime? AttendanceMarkedAt { get; set; }
    public bool IsEventCancelled { get; set; }
}

public class BookingResponseDto
{
    public BookingDto Booking { get; set; } = new();
    public string Message { get; set; } = string.Empty;
    public bool IsWaitlisted => Booking.Status == BookingStatus.Waitlisted;
}
