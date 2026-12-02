using System.Security.Claims;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    private readonly IEventService _eventService;

    public EventsController(IEventService eventService)
    {
        _eventService = eventService;
    }

    /// <summary>
    /// Search and filter events with pagination (Public).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetEvents([FromQuery] EventQueryParameters parameters)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);
        var isOrganiser = User.IsInRole(UserRoles.EventOrganiser);
        var requestsOwnerScopedEvents =
            (parameters.Status.HasValue && parameters.Status != EventStatus.Published)
            || !string.IsNullOrWhiteSpace(parameters.OrganiserId);

        if (requestsOwnerScopedEvents && !isSuperAdmin)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized();
            }

            if (!isOrganiser || string.IsNullOrEmpty(currentUserId))
            {
                return Forbid();
            }

            if (!string.IsNullOrWhiteSpace(parameters.OrganiserId)
                && parameters.OrganiserId != currentUserId)
            {
                return Forbid();
            }

            parameters.OrganiserId = currentUserId;
        }

        var result = await _eventService.GetEventsAsync(parameters, currentUserId);
        return Ok(result);
    }

    /// <summary>
    /// Get event details by ID (Public, with user-specific booking status if authenticated).
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetEventById(int id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var ev = await _eventService.GetEventByIdAsync(id, currentUserId);
        if (ev == null)
        {
            return NotFound(new { message = $"Event with ID {id} not found." });
        }

        if (ev.Status != EventStatus.Published
            && !User.IsInRole(UserRoles.SuperAdmin)
            && (!User.IsInRole(UserRoles.EventOrganiser) || ev.OrganiserId != currentUserId))
        {
            return NotFound();
        }

        return Ok(ev);
    }

    /// <summary>
    /// Create a new event draft (EventOrganiser or SuperAdmin).
    /// </summary>
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpPost]
    public async Task<IActionResult> CreateEvent([FromBody] CreateEventDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var organiserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var created = await _eventService.CreateEventAsync(dto, organiserId);
        return CreatedAtAction(nameof(GetEventById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Update an existing event (EventOrganiser owns it, or SuperAdmin).
    /// </summary>
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateEvent(int id, [FromBody] UpdateEventDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);

        var updated = await _eventService.UpdateEventAsync(id, dto, currentUserId, isSuperAdmin);
        return Ok(updated);
    }

    /// <summary>
    /// Delete an event (EventOrganiser owns it, or SuperAdmin).
    /// </summary>
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteEvent(int id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);

        await _eventService.DeleteEventAsync(id, currentUserId, isSuperAdmin);
        return Ok(new { message = "Event deleted successfully." });
    }

    /// <summary>
    /// Publish an event making it available for registration (EventOrganiser or SuperAdmin).
    /// </summary>
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpPatch("{id}/publish")]
    public async Task<IActionResult> PublishEvent(int id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);

        var published = await _eventService.PublishEventAsync(id, currentUserId, isSuperAdmin);
        return Ok(published);
    }

    /// <summary>
    /// Cancel an event and notify all registered participants (EventOrganiser or SuperAdmin).
    /// </summary>
    [Authorize(Roles = $"{UserRoles.EventOrganiser},{UserRoles.SuperAdmin}")]
    [HttpPatch("{id}/cancel")]
    public async Task<IActionResult> CancelEvent(int id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isSuperAdmin = User.IsInRole(UserRoles.SuperAdmin);

        var cancelled = await _eventService.CancelEventAsync(id, currentUserId, isSuperAdmin);
        return Ok(cancelled);
    }
}
