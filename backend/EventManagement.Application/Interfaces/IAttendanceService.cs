using EventManagement.Application.DTOs.Attendance;

namespace EventManagement.Application.Interfaces;

public interface IAttendanceService
{
    Task<AttendanceRecordDto> MarkAttendanceAsync(
        int eventId,
        int bookingId,
        string currentUserId,
        bool isSuperAdmin,
        bool? isPresent);

    Task<IEnumerable<AttendanceRecordDto>> GetParticipantHistoryAsync(string userId);

    Task<AttendanceReportDto> GetEventReportAsync(int eventId, string currentUserId, bool isSuperAdmin);
}
