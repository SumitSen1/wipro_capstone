using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;

namespace EventManagement.Application.Interfaces;

public interface IEventService
{
    Task<PagedResultDto<EventDto>> GetEventsAsync(EventQueryParameters parameters, string? currentUserId = null);
    Task<EventDetailDto?> GetEventByIdAsync(int id, string? currentUserId = null);
    Task<EventDto> CreateEventAsync(CreateEventDto dto, string organiserId);
    Task<EventDto> UpdateEventAsync(int id, UpdateEventDto dto, string currentUserId, bool isSuperAdmin);
    Task<bool> DeleteEventAsync(int id, string currentUserId, bool isSuperAdmin);
    Task<EventDto> PublishEventAsync(int id, string currentUserId, bool isSuperAdmin);
    Task<EventDto> CancelEventAsync(int id, string currentUserId, bool isSuperAdmin);
}
