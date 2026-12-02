using EventManagement.Application.DTOs.Reports;

namespace EventManagement.Application.Interfaces;

public interface IReportingService
{
    Task<EventAggregateReportDto> GetEventAggregateAsync(ReportQueryParameters parameters);
    Task<AttendanceAggregateReportDto> GetAttendanceAggregateAsync(ReportQueryParameters parameters);
}
