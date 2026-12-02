using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Reports;

public class ReportQueryParameters : IValidatableObject
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate > ToDate)
        {
            yield return new ValidationResult(
                "FromDate must be earlier than or equal to ToDate.",
                [nameof(FromDate), nameof(ToDate)]);
        }
    }
}

public class CategoryEventCountDto
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int EventCount { get; set; }
}

public class EventAggregateReportDto
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int TotalEvents { get; set; }
    public int DraftEvents { get; set; }
    public int PublishedEvents { get; set; }
    public int CancelledEvents { get; set; }
    public int CompletedEvents { get; set; }
    public int ConfirmedBookings { get; set; }
    public int WaitlistedBookings { get; set; }
    public int CancelledBookings { get; set; }
    public IReadOnlyList<CategoryEventCountDto> EventsByCategory { get; set; } = [];
}

public class EventAttendanceSummaryDto
{
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public int TotalParticipants { get; set; }
    public int PresentCount { get; set; }
    public int AbsentCount { get; set; }
    public int UnmarkedCount { get; set; }
}

public class AttendanceAggregateReportDto
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int TotalEvents { get; set; }
    public int TotalParticipants { get; set; }
    public int PresentCount { get; set; }
    public int AbsentCount { get; set; }
    public int UnmarkedCount { get; set; }
    public IReadOnlyList<EventAttendanceSummaryDto> Events { get; set; } = [];
}
