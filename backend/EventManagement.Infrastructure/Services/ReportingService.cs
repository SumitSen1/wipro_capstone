using EventManagement.Application.DTOs.Reports;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class ReportingService : IReportingService
{
    private readonly ApplicationDbContext _context;

    public ReportingService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<EventAggregateReportDto> GetEventAggregateAsync(ReportQueryParameters parameters)
    {
        ValidateDateRange(parameters);
        var events = ApplyDateRange(_context.Events.AsNoTracking(), parameters);
        var statusCounts = await events
            .GroupBy(eventItem => eventItem.Status)
            .ToDictionaryAsync(group => group.Key, group => group.Count());
        var categoryCounts = await events
            .GroupBy(eventItem => new
            {
                eventItem.CategoryId,
                CategoryName = eventItem.Category != null ? eventItem.Category.Name : string.Empty
            })
            .Select(group => new CategoryEventCountDto
            {
                CategoryId = group.Key.CategoryId,
                CategoryName = group.Key.CategoryName,
                EventCount = group.Count()
            })
            .OrderBy(category => category.CategoryName)
            .ToListAsync();

        var bookings = _context.Bookings
            .AsNoTracking()
            .Where(booking => booking.Event != null);
        if (parameters.FromDate.HasValue)
        {
            bookings = bookings.Where(booking => booking.Event!.StartDate >= parameters.FromDate.Value);
        }
        if (parameters.ToDate.HasValue)
        {
            bookings = bookings.Where(booking => booking.Event!.StartDate <= parameters.ToDate.Value);
        }

        var bookingCounts = await bookings
            .GroupBy(booking => booking.Status)
            .ToDictionaryAsync(group => group.Key, group => group.Count());

        return new EventAggregateReportDto
        {
            FromDate = parameters.FromDate,
            ToDate = parameters.ToDate,
            TotalEvents = statusCounts.Values.Sum(),
            DraftEvents = CountFor(statusCounts, EventStatus.Draft),
            PublishedEvents = CountFor(statusCounts, EventStatus.Published),
            CancelledEvents = CountFor(statusCounts, EventStatus.Cancelled),
            CompletedEvents = CountFor(statusCounts, EventStatus.Completed),
            ConfirmedBookings = CountFor(bookingCounts, BookingStatus.Confirmed),
            WaitlistedBookings = CountFor(bookingCounts, BookingStatus.Waitlisted),
            CancelledBookings = CountFor(bookingCounts, BookingStatus.Cancelled),
            EventsByCategory = categoryCounts
        };
    }

    public async Task<AttendanceAggregateReportDto> GetAttendanceAggregateAsync(ReportQueryParameters parameters)
    {
        ValidateDateRange(parameters);
        var eventSummaries = await ApplyDateRange(
                _context.Events.AsNoTracking()
                    .Where(eventItem => eventItem.Status != EventStatus.Cancelled),
                parameters)
            .Select(eventItem => new EventAttendanceSummaryDto
            {
                EventId = eventItem.Id,
                EventTitle = eventItem.Title,
                StartDate = eventItem.StartDate,
                TotalParticipants = eventItem.Bookings.Count(booking =>
                    booking.Status == BookingStatus.Confirmed),
                PresentCount = eventItem.Bookings.Count(booking =>
                    booking.Status == BookingStatus.Confirmed
                    && booking.Attendance != null
                    && booking.Attendance.MarkedAt != null
                    && booking.Attendance.IsPresent),
                AbsentCount = eventItem.Bookings.Count(booking =>
                    booking.Status == BookingStatus.Confirmed
                    && booking.Attendance != null
                    && booking.Attendance.MarkedAt != null
                    && !booking.Attendance.IsPresent),
                UnmarkedCount = eventItem.Bookings.Count(booking =>
                    booking.Status == BookingStatus.Confirmed
                    && (booking.Attendance == null || booking.Attendance.MarkedAt == null))
            })
            .OrderBy(eventItem => eventItem.StartDate)
            .ThenBy(eventItem => eventItem.EventId)
            .ToListAsync();

        return new AttendanceAggregateReportDto
        {
            FromDate = parameters.FromDate,
            ToDate = parameters.ToDate,
            TotalEvents = eventSummaries.Count,
            TotalParticipants = eventSummaries.Sum(eventItem => eventItem.TotalParticipants),
            PresentCount = eventSummaries.Sum(eventItem => eventItem.PresentCount),
            AbsentCount = eventSummaries.Sum(eventItem => eventItem.AbsentCount),
            UnmarkedCount = eventSummaries.Sum(eventItem => eventItem.UnmarkedCount),
            Events = eventSummaries
        };
    }

    private static IQueryable<Event> ApplyDateRange(
        IQueryable<Event> query,
        ReportQueryParameters parameters)
    {
        if (parameters.FromDate.HasValue)
        {
            query = query.Where(eventItem => eventItem.StartDate >= parameters.FromDate.Value);
        }
        if (parameters.ToDate.HasValue)
        {
            query = query.Where(eventItem => eventItem.StartDate <= parameters.ToDate.Value);
        }

        return query;
    }

    private static void ValidateDateRange(ReportQueryParameters parameters)
    {
        if (parameters.FromDate.HasValue
            && parameters.ToDate.HasValue
            && parameters.FromDate.Value > parameters.ToDate.Value)
        {
            throw new ArgumentException("FromDate must be earlier than or equal to ToDate.");
        }
    }

    private static int CountFor<TStatus>(
        IReadOnlyDictionary<TStatus, int> counts,
        TStatus status)
        where TStatus : notnull =>
        counts.TryGetValue(status, out var count) ? count : 0;
}
