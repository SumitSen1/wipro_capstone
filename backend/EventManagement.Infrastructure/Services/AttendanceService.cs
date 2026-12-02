using System.Data;
using EventManagement.Application.DTOs.Attendance;
using EventManagement.Application.Exceptions;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class AttendanceService : IAttendanceService
{
    private readonly ApplicationDbContext _context;

    public AttendanceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<AttendanceRecordDto> MarkAttendanceAsync(
        int eventId,
        int bookingId,
        string currentUserId,
        bool isSuperAdmin,
        bool? isPresent)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var ev = await _context.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (ev == null)
            {
                throw new KeyNotFoundException("Event not found.");
            }

            if (!isSuperAdmin && ev.OrganiserId != currentUserId)
            {
                throw new ForbiddenAccessException("You are not authorized to manage attendance for this event.");
            }

            if (ev.Status == EventStatus.Cancelled)
            {
                throw new InvalidOperationException("Attendance cannot be changed for a cancelled event.");
            }

            var booking = await _context.Bookings
                .Include(b => b.User)
                .Include(b => b.Attendance)
                .FirstOrDefaultAsync(b => b.Id == bookingId && b.EventId == eventId);

            if (booking == null)
            {
                throw new KeyNotFoundException("Booking not found for this event.");
            }

            if (booking.Status != BookingStatus.Confirmed)
            {
                throw new InvalidOperationException("Attendance can only be marked for confirmed bookings.");
            }

            var attendance = booking.Attendance;
            if (attendance == null)
            {
                attendance = new Attendance { BookingId = booking.Id, Booking = booking };
                _context.Attendances.Add(attendance);
            }

            attendance.IsPresent = isPresent ?? false;
            attendance.MarkedAt = isPresent.HasValue ? DateTime.UtcNow : null;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return ToDto(booking, attendance, ev.Title);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IEnumerable<AttendanceRecordDto>> GetParticipantHistoryAsync(string userId)
    {
        return await _context.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == userId && b.Status == BookingStatus.Confirmed)
            .OrderByDescending(b => b.Event!.StartDate)
            .Select(b => new AttendanceRecordDto
            {
                BookingId = b.Id,
                EventId = b.EventId,
                EventTitle = b.Event != null ? b.Event.Title : string.Empty,
                ParticipantId = b.UserId,
                ParticipantName = b.User != null ? b.User.FullName : string.Empty,
                ParticipantEmail = b.User != null ? b.User.Email ?? string.Empty : string.Empty,
                IsPresent = b.Attendance != null && b.Attendance.MarkedAt.HasValue
                    ? b.Attendance.IsPresent
                    : null,
                MarkedAt = b.Attendance != null ? b.Attendance.MarkedAt : null,
                IsEventCancelled = b.Event != null && b.Event.Status == EventStatus.Cancelled
            })
            .ToListAsync();
    }

    public async Task<AttendanceReportDto> GetEventReportAsync(
        int eventId,
        string currentUserId,
        bool isSuperAdmin)
    {
        var ev = await _context.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId);

        if (ev == null)
        {
            throw new KeyNotFoundException("Event not found.");
        }

        if (!isSuperAdmin && ev.OrganiserId != currentUserId)
        {
            throw new ForbiddenAccessException("You are not authorized to view attendance for this event.");
        }

        var participants = await _context.Bookings
            .AsNoTracking()
            .Where(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed)
            .OrderBy(b => b.BookingDate)
            .Select(b => new AttendanceRecordDto
            {
                BookingId = b.Id,
                EventId = b.EventId,
                EventTitle = ev.Title,
                ParticipantId = b.UserId,
                ParticipantName = b.User != null ? b.User.FullName : string.Empty,
                ParticipantEmail = b.User != null ? b.User.Email ?? string.Empty : string.Empty,
                IsPresent = b.Attendance != null && b.Attendance.MarkedAt.HasValue
                    ? b.Attendance.IsPresent
                    : null,
                MarkedAt = b.Attendance != null ? b.Attendance.MarkedAt : null,
                IsEventCancelled = ev.Status == EventStatus.Cancelled
            })
            .ToListAsync();

        var isEventCancelled = ev.Status == EventStatus.Cancelled;
        return new AttendanceReportDto
        {
            EventId = ev.Id,
            EventTitle = ev.Title,
            TotalParticipants = participants.Count,
            PresentCount = isEventCancelled
                ? 0
                : participants.Count(p => p.MarkedAt.HasValue && p.IsPresent == true),
            AbsentCount = isEventCancelled
                ? 0
                : participants.Count(p => p.MarkedAt.HasValue && p.IsPresent == false),
            UnmarkedCount = isEventCancelled ? 0 : participants.Count(p => !p.MarkedAt.HasValue),
            IsEventCancelled = isEventCancelled,
            Participants = participants
        };
    }

    private static AttendanceRecordDto ToDto(Booking booking, Attendance attendance, string eventTitle) =>
        new()
        {
            BookingId = booking.Id,
            EventId = booking.EventId,
            EventTitle = eventTitle,
            ParticipantId = booking.UserId,
            ParticipantName = booking.User?.FullName ?? string.Empty,
            ParticipantEmail = booking.User?.Email ?? string.Empty,
            IsPresent = attendance.MarkedAt.HasValue ? attendance.IsPresent : null,
            MarkedAt = attendance.MarkedAt
        };
}
