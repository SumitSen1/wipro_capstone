using System.Data;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Exceptions;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class EventService : IEventService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationService _notificationService;

    public EventService(ApplicationDbContext context, INotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<PagedResultDto<EventDto>> GetEventsAsync(EventQueryParameters parameters, string? currentUserId = null)
    {
        var query = _context.Events
            .Include(e => e.Category)
            .Include(e => e.Organiser)
            .Include(e => e.Bookings)
            .AsNoTracking()
            .AsQueryable();

        // 1. Filter by Status
        if (parameters.Status.HasValue)
        {
            query = query.Where(e => e.Status == parameters.Status.Value);
        }
        else if (string.IsNullOrEmpty(parameters.OrganiserId))
        {
            // Default public view only displays Published events
            query = query.Where(e => e.Status == EventStatus.Published);
        }

        // 2. Filter by Category
        if (parameters.CategoryId.HasValue)
        {
            query = query.Where(e => e.CategoryId == parameters.CategoryId.Value);
        }

        // 3. Filter by Organiser
        if (!string.IsNullOrEmpty(parameters.OrganiserId))
        {
            query = query.Where(e => e.OrganiserId == parameters.OrganiserId);
        }

        // 4. Filter by Date range
        if (parameters.FromDate.HasValue)
        {
            query = query.Where(e => e.StartDate >= parameters.FromDate.Value);
        }

        if (parameters.ToDate.HasValue)
        {
            query = query.Where(e => e.EndDate <= parameters.ToDate.Value);
        }

        // 5. Search by keyword
        if (!string.IsNullOrWhiteSpace(parameters.Search))
        {
            var search = parameters.Search.Trim().ToLower();
            query = query.Where(e => e.Title.ToLower().Contains(search) 
                                  || e.Description.ToLower().Contains(search) 
                                  || e.Location.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync();

        // Pagination
        var pageNumber = Math.Max(1, parameters.PageNumber);
        var pageSize = Math.Clamp(parameters.PageSize, 1, 50);

        var events = await query
            .OrderBy(e => e.StartDate)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new EventDto
            {
                Id = e.Id,
                Title = e.Title,
                Description = e.Description,
                CategoryId = e.CategoryId,
                CategoryName = e.Category != null ? e.Category.Name : string.Empty,
                OrganiserId = e.OrganiserId,
                OrganiserName = e.Organiser != null ? e.Organiser.FullName : string.Empty,
                StartDate = e.StartDate,
                EndDate = e.EndDate,
                Location = e.Location,
                Capacity = e.Capacity,
                ConfirmedBookingsCount = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
                WaitlistCount = e.Bookings.Count(b => b.Status == BookingStatus.Waitlisted),
                Status = e.Status,
                CreatedAt = e.CreatedAt
            })
            .ToListAsync();

        return new PagedResultDto<EventDto>
        {
            Items = events,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<EventDetailDto?> GetEventByIdAsync(int id, string? currentUserId = null)
    {
        var e = await _context.Events
            .Include(ev => ev.Category)
            .Include(ev => ev.Organiser)
            .Include(ev => ev.Bookings)
            .AsNoTracking()
            .FirstOrDefaultAsync(ev => ev.Id == id);

        if (e == null)
        {
            return null;
        }

        var confirmedCount = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed);
        var waitlistCount = e.Bookings.Count(b => b.Status == BookingStatus.Waitlisted);

        Booking? userBooking = null;
        if (!string.IsNullOrEmpty(currentUserId))
        {
            userBooking = e.Bookings.FirstOrDefault(b => b.UserId == currentUserId && b.Status != BookingStatus.Cancelled);
        }

        return new EventDetailDto
        {
            Id = e.Id,
            Title = e.Title,
            Description = e.Description,
            CategoryId = e.CategoryId,
            CategoryName = e.Category?.Name ?? string.Empty,
            OrganiserId = e.OrganiserId,
            OrganiserName = e.Organiser?.FullName ?? string.Empty,
            OrganiserEmail = e.Organiser?.Email ?? string.Empty,
            StartDate = e.StartDate,
            EndDate = e.EndDate,
            Location = e.Location,
            Capacity = e.Capacity,
            ConfirmedBookingsCount = confirmedCount,
            WaitlistCount = waitlistCount,
            Status = e.Status,
            CreatedAt = e.CreatedAt,
            IsCurrentUserBooked = userBooking != null,
            CurrentUserBookingStatus = userBooking?.Status,
            CurrentUserBookingId = userBooking?.Id
        };
    }

    public async Task<EventDto> CreateEventAsync(CreateEventDto dto, string organiserId)
    {
        var categoryExists = await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId);
        if (!categoryExists)
        {
            throw new ArgumentException("The specified Category does not exist.");
        }

        var newEvent = new Event
        {
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            CategoryId = dto.CategoryId,
            OrganiserId = organiserId,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Location = dto.Location.Trim(),
            Capacity = dto.Capacity,
            Status = EventStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };

        _context.Events.Add(newEvent);
        await _context.SaveChangesAsync();

        return (await GetEventByIdAsync(newEvent.Id))!;
    }

    public async Task<EventDto> UpdateEventAsync(int id, UpdateEventDto dto, string currentUserId, bool isSuperAdmin)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id);
            if (ev == null)
            {
                throw new KeyNotFoundException("Event not found.");
            }

            if (!isSuperAdmin && ev.OrganiserId != currentUserId)
            {
                throw new ForbiddenAccessException("You are not authorized to modify this event.");
            }

            var confirmedBookingsCount = await _context.Bookings
                .CountAsync(booking => booking.EventId == id && booking.Status == BookingStatus.Confirmed);
            if (dto.Capacity < confirmedBookingsCount)
            {
                throw new InvalidOperationException(
                    $"Capacity cannot be lower than the {confirmedBookingsCount} confirmed bookings.");
            }

            var categoryExists = await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId);
            if (!categoryExists)
            {
                throw new ArgumentException("The specified Category does not exist.");
            }

            ev.Title = dto.Title.Trim();
            ev.Description = dto.Description.Trim();
            ev.CategoryId = dto.CategoryId;
            ev.StartDate = dto.StartDate;
            ev.EndDate = dto.EndDate;
            ev.Location = dto.Location.Trim();
            ev.Capacity = dto.Capacity;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return (await GetEventByIdAsync(id))!;
    }

    public async Task<bool> DeleteEventAsync(int id, string currentUserId, bool isSuperAdmin)
    {
        var ev = await _context.Events
            .Include(e => e.Bookings)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (ev == null)
        {
            throw new KeyNotFoundException("Event not found.");
        }

        if (!isSuperAdmin && ev.OrganiserId != currentUserId)
        {
            throw new ForbiddenAccessException("You are not authorized to delete this event.");
        }

        var hasConfirmedBookings = ev.Bookings.Any(b => b.Status == BookingStatus.Confirmed);
        if (hasConfirmedBookings)
        {
            throw new InvalidOperationException("Cannot delete an event with confirmed bookings. Please cancel the event instead.");
        }

        _context.Events.Remove(ev);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<EventDto> PublishEventAsync(int id, string currentUserId, bool isSuperAdmin)
    {
        var ev = await _context.Events.FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null)
        {
            throw new KeyNotFoundException("Event not found.");
        }

        if (!isSuperAdmin && ev.OrganiserId != currentUserId)
        {
            throw new ForbiddenAccessException("You are not authorized to publish this event.");
        }

        if (ev.Status == EventStatus.Cancelled)
        {
            throw new InvalidOperationException("Cannot publish a cancelled event.");
        }

        ev.Status = EventStatus.Published;
        await _context.SaveChangesAsync();

        return (await GetEventByIdAsync(ev.Id))!;
    }

    public async Task<EventDto> CancelEventAsync(int id, string currentUserId, bool isSuperAdmin)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var ev = await _context.Events
                .Include(e => e.Bookings)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (ev == null)
            {
                throw new KeyNotFoundException("Event not found.");
            }

            if (!isSuperAdmin && ev.OrganiserId != currentUserId)
            {
                throw new ForbiddenAccessException("You are not authorized to cancel this event.");
            }

            if (ev.Status != EventStatus.Cancelled)
            {
                ev.Status = EventStatus.Cancelled;
                await _context.SaveChangesAsync();

                var activeUserIds = ev.Bookings
                    .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Waitlisted)
                    .Select(b => b.UserId)
                    .Distinct()
                    .ToList();

                foreach (var userId in activeUserIds)
                {
                    await _notificationService.CreateNotificationAsync(
                        userId,
                        $"The event '{ev.Title}' scheduled for {ev.StartDate:f} has been cancelled by the organiser.",
                        NotificationType.EventCancelled,
                        ev.Id);
                }

                if (isSuperAdmin)
                {
                    await _notificationService.CreateNotificationAsync(
                        ev.OrganiserId,
                        $"Event '{ev.Title}' was cancelled by a Super Admin. {activeUserIds.Count} active participant bookings were affected.",
                        NotificationType.EventCancelled,
                        ev.Id);
                }
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return (await GetEventByIdAsync(id))!;
    }
}
