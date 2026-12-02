using System.Data;
using EventManagement.Application.DTOs.Bookings;
using EventManagement.Application.Exceptions;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class BookingService : IBookingService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationService _notificationService;

    public BookingService(ApplicationDbContext context, INotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<BookingResponseDto> BookEventAsync(int eventId, string userId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var ev = await _context.Events
                .Include(e => e.Category)
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (ev == null)
            {
                throw new KeyNotFoundException("Event not found.");
            }

            if (ev.Status != EventStatus.Published)
            {
                throw new InvalidOperationException("This event is not currently published or open for registration.");
            }

            if (ev.StartDate <= DateTime.UtcNow)
            {
                throw new InvalidOperationException("Registration has closed because the event has already started.");
            }

            if (ev.Capacity <= 0)
            {
                throw new InvalidOperationException("This event has no available capacity.");
            }

            var existingActiveBooking = await _context.Bookings
                .AnyAsync(b => b.EventId == eventId && b.UserId == userId && b.Status != BookingStatus.Cancelled);

            if (existingActiveBooking)
            {
                throw new BookingConflictException("You already have an active booking or waitlist entry for this event.");
            }

            var confirmedCount = await _context.Bookings
                .CountAsync(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed);
            var user = await _context.Users.FindAsync(userId);

            Booking booking;
            string userMessage;

            if (confirmedCount < ev.Capacity)
            {
                // Seats are available -> Confirmed Booking
                booking = new Booking
                {
                    EventId = eventId,
                    UserId = userId,
                    BookingDate = DateTime.UtcNow,
                    Status = BookingStatus.Confirmed
                };

                _context.Bookings.Add(booking);
                await _context.SaveChangesAsync();

                // Create initial Attendance record for confirmed attendee
                _context.Attendances.Add(new Attendance
                {
                    BookingId = booking.Id,
                    IsPresent = false
                });
                await _context.SaveChangesAsync();

                userMessage = "Registration confirmed successfully! Your seat has been reserved.";

                // Send in-app notification
                await _notificationService.CreateNotificationAsync(
                    userId,
                    $"Your registration for '{ev.Title}' is confirmed! Event location: {ev.Location} at {ev.StartDate:f}.",
                    NotificationType.BookingConfirmed,
                    ev.Id);

                await _notificationService.CreateNotificationAsync(
                    ev.OrganiserId,
                    $"Participant '{user?.FullName ?? userId}' ({user?.Email ?? "unknown email"}) booked event '{ev.Title}' (booking #{booking.Id}). Confirmed bookings: {confirmedCount + 1}/{ev.Capacity}.",
                    NotificationType.BookingConfirmed,
                    ev.Id);

                if (confirmedCount + 1 == ev.Capacity)
                {
                    await _notificationService.CreateNotificationAsync(
                        ev.OrganiserId,
                        $"Event '{ev.Title}' has reached full capacity ({ev.Capacity} confirmed bookings). The final booking was #{booking.Id} by {user?.FullName ?? userId}.",
                        NotificationType.EventAtCapacity,
                        ev.Id);
                }
            }
            else
            {
                // Capacity is full -> Place in Waitlist
                booking = new Booking
                {
                    EventId = eventId,
                    UserId = userId,
                    BookingDate = DateTime.UtcNow,
                    Status = BookingStatus.Waitlisted
                };

                _context.Bookings.Add(booking);
                await _context.SaveChangesAsync();

                userMessage = $"Event has reached full capacity ({ev.Capacity} seats). You have been placed on the waitlist.";

                // Send in-app notification
                await _notificationService.CreateNotificationAsync(
                    userId,
                    $"The event '{ev.Title}' has reached maximum capacity. You have been placed on the priority waitlist.",
                    NotificationType.WaitlistJoined,
                    ev.Id);
            }

            await transaction.CommitAsync();

            return new BookingResponseDto
            {
                Message = userMessage,
                Booking = new BookingDto
                {
                    Id = booking.Id,
                    UserId = booking.UserId,
                    UserName = user?.FullName ?? string.Empty,
                    UserEmail = user?.Email ?? string.Empty,
                    EventId = ev.Id,
                    EventTitle = ev.Title,
                    EventCategoryName = ev.Category?.Name ?? string.Empty,
                    EventStartDate = ev.StartDate,
                    EventEndDate = ev.EndDate,
                    EventLocation = ev.Location,
                    BookingDate = booking.BookingDate,
                    Status = booking.Status,
                    IsPresent = false
                }
            };
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();

            if (await _context.Bookings.AnyAsync(
                    b => b.EventId == eventId && b.UserId == userId && b.Status != BookingStatus.Cancelled))
            {
                throw new BookingConflictException("You already have an active booking or waitlist entry for this event.");
            }

            throw;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IEnumerable<BookingDto>> GetUserBookingsAsync(string userId)
    {
        return await _context.Bookings
            .Include(b => b.Event)
                .ThenInclude(e => e!.Category)
            .Include(b => b.User)
            .Include(b => b.Attendance)
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.BookingDate)
            .Select(b => new BookingDto
            {
                Id = b.Id,
                UserId = b.UserId,
                UserName = b.User != null ? b.User.FullName : string.Empty,
                UserEmail = b.User != null ? b.User.Email ?? string.Empty : string.Empty,
                EventId = b.EventId,
                EventTitle = b.Event != null ? b.Event.Title : string.Empty,
                EventCategoryName = b.Event != null && b.Event.Category != null ? b.Event.Category.Name : string.Empty,
                EventStartDate = b.Event != null ? b.Event.StartDate : DateTime.MinValue,
                EventEndDate = b.Event != null ? b.Event.EndDate : DateTime.MinValue,
                EventLocation = b.Event != null ? b.Event.Location : string.Empty,
                BookingDate = b.BookingDate,
                Status = b.Status,
                IsPresent = b.Attendance != null && b.Attendance.MarkedAt.HasValue
                    ? b.Attendance.IsPresent
                    : null,
                AttendanceMarkedAt = b.Attendance != null ? b.Attendance.MarkedAt : null,
                IsEventCancelled = b.Event != null && b.Event.Status == EventStatus.Cancelled
            })
            .ToListAsync();
    }

    public async Task<BookingDto?> GetBookingByIdAsync(int id, string currentUserId, bool isElevated)
    {
        var b = await _context.Bookings
            .Include(bk => bk.Event)
                .ThenInclude(e => e!.Category)
            .Include(bk => bk.User)
            .Include(bk => bk.Attendance)
            .AsNoTracking()
            .FirstOrDefaultAsync(bk => bk.Id == id);

        if (b == null)
        {
            return null;
        }

        if (!isElevated && b.UserId != currentUserId && b.Event?.OrganiserId != currentUserId)
        {
            throw new ForbiddenAccessException("You are not authorized to view this booking.");
        }

        return new BookingDto
        {
            Id = b.Id,
            UserId = b.UserId,
            UserName = b.User?.FullName ?? string.Empty,
            UserEmail = b.User?.Email ?? string.Empty,
            EventId = b.EventId,
            EventTitle = b.Event?.Title ?? string.Empty,
            EventCategoryName = b.Event?.Category?.Name ?? string.Empty,
            EventStartDate = b.Event?.StartDate ?? DateTime.MinValue,
            EventEndDate = b.Event?.EndDate ?? DateTime.MinValue,
            EventLocation = b.Event?.Location ?? string.Empty,
            BookingDate = b.BookingDate,
            Status = b.Status,
            IsPresent = b.Attendance?.MarkedAt.HasValue == true ? b.Attendance.IsPresent : null,
            AttendanceMarkedAt = b.Attendance?.MarkedAt,
            IsEventCancelled = b.Event?.Status == EventStatus.Cancelled
        };
    }

    public async Task<bool> CancelBookingAsync(int id, string currentUserId, bool isElevated)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var booking = await _context.Bookings
                .Include(b => b.Event)
                .Include(b => b.User)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (booking == null)
            {
                throw new KeyNotFoundException("Booking not found.");
            }

            if (!isElevated && booking.UserId != currentUserId && booking.Event?.OrganiserId != currentUserId)
            {
                throw new ForbiddenAccessException("You are not authorized to cancel this booking.");
            }

            if (booking.Status == BookingStatus.Cancelled)
            {
                await transaction.CommitAsync();
                return true;
            }

            var previousStatus = booking.Status;
            booking.Status = BookingStatus.Cancelled;
            await _context.SaveChangesAsync();

            // Notify user of cancellation
            await _notificationService.CreateNotificationAsync(
                booking.UserId,
                $"Your booking for '{booking.Event?.Title}' has been cancelled.",
                NotificationType.BookingCancelled,
                booking.EventId);

            if (previousStatus == BookingStatus.Confirmed
                && booking.UserId == currentUserId
                && booking.Event is { } cancelledEvent)
            {
                await _notificationService.CreateNotificationAsync(
                    cancelledEvent.OrganiserId,
                    $"Participant '{booking.User?.FullName ?? booking.UserId}' cancelled booking #{booking.Id} for event '{cancelledEvent.Title}'.",
                    NotificationType.BookingCancelled,
                    booking.EventId);
            }

            // If a CONFIRMED seat was freed up, promote the earliest WAITLISTED participant (FIFO)
            if (previousStatus == BookingStatus.Confirmed
                && booking.Event is { Status: EventStatus.Published } ev
                && ev.StartDate > DateTime.UtcNow)
            {
                var confirmedCount = await _context.Bookings
                    .CountAsync(b => b.EventId == booking.EventId && b.Status == BookingStatus.Confirmed);
                var nextWaitlisted = confirmedCount < ev.Capacity
                    ? await _context.Bookings
                        .Include(b => b.User)
                        .Where(b => b.EventId == booking.EventId
                            && b.Status == BookingStatus.Waitlisted
                            && b.User != null
                            && b.User.IsActive)
                        .OrderBy(b => b.BookingDate)
                        .ThenBy(b => b.Id)
                        .FirstOrDefaultAsync()
                    : null;

                if (nextWaitlisted != null)
                {
                    nextWaitlisted.Status = BookingStatus.Confirmed;

                    _context.Attendances.Add(new Attendance
                    {
                        BookingId = nextWaitlisted.Id,
                        IsPresent = false
                    });

                    await _context.SaveChangesAsync();

                    // Send waitlist promotion notification
                    await _notificationService.CreateNotificationAsync(
                        nextWaitlisted.UserId,
                        $"Great news! A seat opened up for '{ev.Title}' and your waitlist entry has been promoted to CONFIRMED!",
                        NotificationType.WaitlistPromoted,
                        booking.EventId);

                    if (confirmedCount + 1 == ev.Capacity)
                    {
                        await _notificationService.CreateNotificationAsync(
                            ev.OrganiserId,
                            $"Event '{ev.Title}' has reached full capacity ({ev.Capacity} confirmed bookings) after waitlist promotion. The promoted booking was #{nextWaitlisted.Id} for {nextWaitlisted.User?.FullName ?? nextWaitlisted.UserId}.",
                            NotificationType.EventAtCapacity,
                            booking.EventId);
                    }
                }
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<IEnumerable<BookingDto>> GetEventBookingsAsync(int eventId, string currentUserId, bool isSuperAdmin)
    {
        var ev = await _context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId);
        if (ev == null)
        {
            throw new KeyNotFoundException("Event not found.");
        }

        if (!isSuperAdmin && ev.OrganiserId != currentUserId)
        {
            throw new ForbiddenAccessException("You are not authorized to view participants for this event.");
        }

        return await _context.Bookings
            .Include(b => b.User)
            .Include(b => b.Attendance)
            .Include(b => b.Event)
                .ThenInclude(e => e!.Category)
            .AsNoTracking()
            .Where(b => b.EventId == eventId)
            .OrderBy(b => b.BookingDate)
            .Select(b => new BookingDto
            {
                Id = b.Id,
                UserId = b.UserId,
                UserName = b.User != null ? b.User.FullName : string.Empty,
                UserEmail = b.User != null ? b.User.Email ?? string.Empty : string.Empty,
                EventId = b.EventId,
                EventTitle = b.Event != null ? b.Event.Title : string.Empty,
                EventCategoryName = b.Event != null && b.Event.Category != null ? b.Event.Category.Name : string.Empty,
                EventStartDate = b.Event != null ? b.Event.StartDate : DateTime.MinValue,
                EventEndDate = b.Event != null ? b.Event.EndDate : DateTime.MinValue,
                EventLocation = b.Event != null ? b.Event.Location : string.Empty,
                BookingDate = b.BookingDate,
                Status = b.Status,
                IsPresent = b.Attendance != null && b.Attendance.MarkedAt.HasValue
                    ? b.Attendance.IsPresent
                    : null,
                AttendanceMarkedAt = b.Attendance != null ? b.Attendance.MarkedAt : null,
                IsEventCancelled = b.Event != null && b.Event.Status == EventStatus.Cancelled
            })
            .ToListAsync();
    }
}
