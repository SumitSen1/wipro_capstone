using System.Security.Claims;
using EventManagement.API.Controllers;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Tests;

public class EventAuthorizationTests
{
    [Fact]
    public async Task GetEvents_RejectsPublicDraftQueries()
    {
        var service = new EventServiceStub();
        var controller = CreateController(service, authenticated: false);

        var result = await controller.GetEvents(new EventQueryParameters { Status = EventStatus.Draft });

        Assert.IsType<UnauthorizedResult>(result);
        Assert.Null(service.LastQuery);
    }

    [Fact]
    public async Task GetEvents_ScopesOrganiserDraftQueriesToTheirOwnEvents()
    {
        const string organiserId = "organiser-123";
        var service = new EventServiceStub();
        var controller = CreateController(service, authenticated: true, organiserId: organiserId);

        var result = await controller.GetEvents(new EventQueryParameters { Status = EventStatus.Draft });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(organiserId, service.LastQuery?.OrganiserId);
    }

    [Theory]
    [InlineData(EventStatus.Draft, true)]
    [InlineData(EventStatus.Cancelled, false)]
    public async Task GetEventById_HidesNonPublishedEventsFromNonOwners(
        EventStatus status,
        bool authenticated)
    {
        var service = new EventServiceStub
        {
            Event = new EventDetailDto
            {
                Id = 42,
                OrganiserId = "owner",
                Status = status
            }
        };
        var controller = CreateController(
            service,
            authenticated,
            participantId: authenticated ? "participant" : null);

        var result = await controller.GetEventById(42);

        Assert.IsType<NotFoundResult>(result);
    }

    private static EventsController CreateController(
        IEventService service,
        bool authenticated,
        string? organiserId = null,
        string? participantId = null)
    {
        var claims = new List<Claim>();
        if (organiserId != null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, organiserId));
            claims.Add(new Claim(ClaimTypes.Role, UserRoles.EventOrganiser));
        }
        if (participantId != null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, participantId));
            claims.Add(new Claim(ClaimTypes.Role, UserRoles.Participant));
        }

        var identity = new ClaimsIdentity(claims, authenticated ? "Bearer" : null);
        var controller = new EventsController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            }
        };
        return controller;
    }

    private sealed class EventServiceStub : IEventService
    {
        public EventQueryParameters? LastQuery { get; private set; }
        public EventDetailDto? Event { get; init; }

        public Task<PagedResultDto<EventDto>> GetEventsAsync(
            EventQueryParameters parameters,
            string? currentUserId = null)
        {
            LastQuery = parameters;
            return Task.FromResult(new PagedResultDto<EventDto>());
        }

        public Task<EventDetailDto?> GetEventByIdAsync(int id, string? currentUserId = null) =>
            Task.FromResult(Event);

        public Task<EventDto> CreateEventAsync(CreateEventDto dto, string organiserId) =>
            throw new NotSupportedException();

        public Task<EventDto> UpdateEventAsync(int id, UpdateEventDto dto, string currentUserId, bool isSuperAdmin) =>
            throw new NotSupportedException();

        public Task<bool> DeleteEventAsync(int id, string currentUserId, bool isSuperAdmin) =>
            throw new NotSupportedException();

        public Task<EventDto> PublishEventAsync(int id, string currentUserId, bool isSuperAdmin) =>
            throw new NotSupportedException();

        public Task<EventDto> CancelEventAsync(int id, string currentUserId, bool isSuperAdmin) =>
            throw new NotSupportedException();
    }
}
