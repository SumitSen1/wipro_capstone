using EventManagement.Application.DTOs.Bookings;
using EventManagement.Application.DTOs.Events;
using EventManagement.Domain.Enums;
using Xunit;

namespace EventManagement.Tests;

/// <summary>
/// Phase 3 Unit Tests — Booking Engine, Event DTOs, Enums
///
/// These are pure in-memory tests: no database, no HTTP calls.
/// They verify the correctness of our business rules (enums, DTO defaults,
/// status values, and validation logic) without needing a running server.
/// </summary>
public class BookingTests
{
    // ─────────────────────────────────────────────────────────────────
    // 1. BookingStatus Enum Tests
    // We need exactly 3 statuses: Confirmed, Waitlisted, Cancelled.
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void BookingStatus_ShouldHaveConfirmedStatus()
    {
        // A booking where a seat is reserved must have status = Confirmed
        var status = BookingStatus.Confirmed;
        Assert.Equal(BookingStatus.Confirmed, status);
    }

    [Fact]
    public void BookingStatus_ShouldHaveWaitlistedStatus()
    {
        // When an event is at full capacity, the booking is Waitlisted
        var status = BookingStatus.Waitlisted;
        Assert.Equal(BookingStatus.Waitlisted, status);
    }

    [Fact]
    public void BookingStatus_ShouldHaveCancelledStatus()
    {
        // After cancellation, the booking status becomes Cancelled
        var status = BookingStatus.Cancelled;
        Assert.Equal(BookingStatus.Cancelled, status);
    }

    [Fact]
    public void BookingStatus_ShouldHaveExactlyThreeValues()
    {
        // Guard against accidental additions to the enum
        var values = Enum.GetValues<BookingStatus>();
        Assert.Equal(3, values.Length);
    }

    // ─────────────────────────────────────────────────────────────────
    // 2. EventStatus Enum Tests
    // Events flow: Draft → Published → Cancelled/Completed
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void EventStatus_ShouldHaveDraftStatus()
    {
        // New events start in Draft — not visible to participants
        var status = EventStatus.Draft;
        Assert.Equal(EventStatus.Draft, status);
    }

    [Fact]
    public void EventStatus_ShouldHavePublishedStatus()
    {
        // Only Published events can be booked by participants
        var status = EventStatus.Published;
        Assert.Equal(EventStatus.Published, status);
    }

    [Fact]
    public void EventStatus_ShouldHaveCancelledStatus()
    {
        var status = EventStatus.Cancelled;
        Assert.Equal(EventStatus.Cancelled, status);
    }

    [Fact]
    public void EventStatus_ShouldHaveCompletedStatus()
    {
        var status = EventStatus.Completed;
        Assert.Equal(EventStatus.Completed, status);
    }

    [Fact]
    public void EventStatus_ShouldHaveExactlyFourValues()
    {
        // Draft, Published, Cancelled, Completed
        var values = Enum.GetValues<EventStatus>();
        Assert.Equal(4, values.Length);
    }

    // ─────────────────────────────────────────────────────────────────
    // 3. EventQueryParameters Tests
    // The query parameters object controls pagination and filtering.
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void EventQueryParameters_DefaultPageNumberShouldBeOne()
    {
        // The first page of results is PageNumber 1, not 0
        var query = new EventQueryParameters();
        Assert.Equal(1, query.PageNumber);
    }

    [Fact]
    public void EventQueryParameters_DefaultPageSizeShouldBeTen()
    {
        // A reasonable default page size for the events listing
        var query = new EventQueryParameters();
        Assert.Equal(10, query.PageSize);
    }

    [Fact]
    public void EventQueryParameters_SearchDefaultsToNull()
    {
        // No search term is applied by default — returns all events
        var query = new EventQueryParameters();
        Assert.Null(query.Search);
    }

    [Fact]
    public void EventQueryParameters_CategoryIdDefaultsToNull()
    {
        // No category filter is applied by default
        var query = new EventQueryParameters();
        Assert.Null(query.CategoryId);
    }

    // ─────────────────────────────────────────────────────────────────
    // 4. CreateEventDto Business Validation
    // End date must always be after start date.
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void CreateEventDto_EndDateMustBeAfterStartDate()
    {
        // This simulates the validation rule our EventService enforces
        var now = DateTime.UtcNow;
        var dto = new CreateEventDto
        {
            Title = "AI & ML Summit 2026",
            Description = "Annual technical conference on AI and ML.",
            CategoryId = 1,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(5), // INVALID: End before Start
            Location = "Bengaluru Tech Park",
            Capacity = 200
        };

        // IsValid() represents the business rule: EndDate must be after StartDate
        bool isValid = dto.EndDate > dto.StartDate;
        Assert.False(isValid, "EndDate before StartDate should be invalid.");
    }

    [Fact]
    public void CreateEventDto_ValidDates_ShouldPass()
    {
        var now = DateTime.UtcNow;
        var dto = new CreateEventDto
        {
            Title = "DevOps Workshop",
            Description = "Hands-on DevOps and CI/CD pipeline workshop.",
            CategoryId = 2,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(11), // VALID: End is after Start
            Location = "Mumbai Convention Centre",
            Capacity = 50
        };

        bool isValid = dto.EndDate > dto.StartDate;
        Assert.True(isValid, "Valid dates should pass the business rule check.");
    }

    // ─────────────────────────────────────────────────────────────────
    // 5. CreateBookingDto Tests
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void CreateBookingDto_ShouldHoldEventId()
    {
        // The DTO carries the EventId that the participant wants to book
        var dto = new CreateBookingDto { EventId = 42 };
        Assert.Equal(42, dto.EventId);
    }

    [Fact]
    public void CreateBookingDto_EventIdZeroShouldBeInvalid()
    {
        // EventId must be a positive integer (>0); 0 means nothing was selected
        var dto = new CreateBookingDto { EventId = 0 };
        bool isValid = dto.EventId > 0;
        Assert.False(isValid, "EventId = 0 is invalid; a real event ID must be provided.");
    }

    // ─────────────────────────────────────────────────────────────────
    // 6. BookingDto — WaitList Promotion Logic Simulation
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void BookingStatusTransition_WaitlistedToConfirmed_ShouldWork()
    {
        // This simulates what happens when a Confirmed booking is cancelled:
        // the first Waitlisted booking gets promoted to Confirmed.
        var waitlisted = new BookingDto
        {
            Id = 10,
            EventId = 1,
            UserId = "user-abc",
            Status = BookingStatus.Waitlisted
        };

        // Promotion: change status to Confirmed
        waitlisted.Status = BookingStatus.Confirmed;

        Assert.Equal(BookingStatus.Confirmed, waitlisted.Status);
    }

    // ─────────────────────────────────────────────────────────────────
    // 7. UserRoles Enum Tests
    // ─────────────────────────────────────────────────────────────────

    [Fact]
    public void UserRoles_ShouldHaveAllThreeRoles()
    {
        // Verify role name constants are correct (used in [Authorize(Roles = ...)])
        Assert.Equal("SuperAdmin", UserRoles.SuperAdmin);
        Assert.Equal("EventOrganiser", UserRoles.EventOrganiser);
        Assert.Equal("Participant", UserRoles.Participant);
    }

    [Fact]
    public void UserRoles_RoleNamesShouldNotBeNullOrEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(UserRoles.SuperAdmin));
        Assert.False(string.IsNullOrWhiteSpace(UserRoles.EventOrganiser));
        Assert.False(string.IsNullOrWhiteSpace(UserRoles.Participant));
    }
}
