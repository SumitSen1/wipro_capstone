using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace EventManagement.Application.DTOs.Attendance;

public class MarkAttendanceDto
{
    [JsonRequired]
    public bool? IsPresent { get; set; }
}

public class AttendanceRecordDto
{
    public int BookingId { get; set; }
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public string ParticipantId { get; set; } = string.Empty;
    public string ParticipantName { get; set; } = string.Empty;
    public string ParticipantEmail { get; set; } = string.Empty;
    public bool? IsPresent { get; set; }
    public DateTime? MarkedAt { get; set; }
    public bool IsEventCancelled { get; set; }
}

public class AttendanceReportDto
{
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public int TotalParticipants { get; set; }
    public int PresentCount { get; set; }
    public int AbsentCount { get; set; }
    public int UnmarkedCount { get; set; }
    public bool IsEventCancelled { get; set; }
    public IReadOnlyList<AttendanceRecordDto> Participants { get; set; } = [];
}
