using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Tests;

public class BookingServiceTests
{
    [Fact]
    public async Task BookEventAsync_ConfirmsWithinCapacity_AndWaitlistsWhenFull()
    {
        await using var database = await BookingTestDatabase.CreateAsync(capacity: 1, "participant-1", "participant-2");

        await using var firstContext = database.CreateContext();
        var firstBooking = await CreateService(firstContext).BookEventAsync(database.EventId, "participant-1");

        await using var secondContext = database.CreateContext();
        var secondBooking = await CreateService(secondContext).BookEventAsync(database.EventId, "participant-2");

        Assert.Equal(BookingStatus.Confirmed, firstBooking.Booking.Status);
        Assert.Equal(BookingStatus.Waitlisted, secondBooking.Booking.Status);
        Assert.True(secondBooking.IsWaitlisted);

        await using var verificationContext = database.CreateContext();
        var notifications = await verificationContext.Notifications.ToListAsync();
        var participantNotificationTypes = notifications
            .Where(n => n.UserId == "participant-1" || n.UserId == "participant-2")
            .Select(n => n.Type)
            .ToList();
        Assert.Contains(NotificationType.BookingConfirmed, participantNotificationTypes);
        Assert.Contains(NotificationType.WaitlistJoined, participantNotificationTypes);

        var organiserBookingNotification = Assert.Single(
            notifications,
            n => n.UserId == "organiser" && n.Type == NotificationType.BookingConfirmed);
        Assert.Equal(database.EventId, organiserBookingNotification.EventId);
        Assert.Contains("Test Event", organiserBookingNotification.Message);
        Assert.Contains("participant-1", organiserBookingNotification.Message);
        Assert.Contains($"booking #{firstBooking.Booking.Id}", organiserBookingNotification.Message);

        var capacityNotification = Assert.Single(
            notifications,
            n => n.UserId == "organiser" && n.Type == NotificationType.EventAtCapacity);
        Assert.Equal(database.EventId, capacityNotification.EventId);
        Assert.Contains("Test Event", capacityNotification.Message);
        Assert.Contains($"final booking was #{firstBooking.Booking.Id}", capacityNotification.Message);
        Assert.DoesNotContain(notifications, n => n.UserId == "other-organiser");
    }

    [Fact]
    public async Task BookEventAsync_NotifiesOrganiserOnlyOnTransitionToFullCapacity()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 2, "participant-1", "participant-2", "participant-3");

        await using (var context = database.CreateContext())
        {
            await CreateService(context).BookEventAsync(database.EventId, "participant-1");
        }

        await using (var context = database.CreateContext())
        {
            Assert.Equal(0, await context.Notifications.CountAsync(
                n => n.UserId == "organiser" && n.Type == NotificationType.EventAtCapacity));
            await CreateService(context).BookEventAsync(database.EventId, "participant-2");
        }

        await using (var context = database.CreateContext())
        {
            Assert.Equal(1, await context.Notifications.CountAsync(
                n => n.UserId == "organiser" && n.Type == NotificationType.EventAtCapacity));
            await CreateService(context).BookEventAsync(database.EventId, "participant-3");
        }

        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Notifications.CountAsync(
            n => n.UserId == "organiser" && n.Type == NotificationType.EventAtCapacity));
    }

    [Fact]
    public async Task BookEventAsync_RejectsDuplicateActiveBooking()
    {
        await using var database = await BookingTestDatabase.CreateAsync(capacity: 2, "participant-1");
        await using var context = database.CreateContext();
        var service = CreateService(context);

        await service.BookEventAsync(database.EventId, "participant-1");

        await Assert.ThrowsAsync<BookingConflictException>(
            () => service.BookEventAsync(database.EventId, "participant-1"));
    }

    [Fact]
    public async Task CancelledEvent_RemainsInBookingHistoryAndRejectsNewBookings()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 1, "participant-1", "participant-2");
        await using var context = database.CreateContext();
        var service = CreateService(context);
        await service.BookEventAsync(database.EventId, "participant-1");

        var ev = await context.Events.SingleAsync(eventItem => eventItem.Id == database.EventId);
        ev.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var history = await service.GetUserBookingsAsync("participant-1");
        var booking = Assert.Single(history);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.True(booking.IsEventCancelled);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BookEventAsync(database.EventId, "participant-2"));
    }

    [Fact]
    public async Task CancelBookingAsync_CancelsBooking_AndHistoryIncludesIt()
    {
        await using var database = await BookingTestDatabase.CreateAsync(capacity: 1, "participant-1");
        int bookingId;

        await using (var context = database.CreateContext())
        {
            var result = await CreateService(context).BookEventAsync(database.EventId, "participant-1");
            bookingId = result.Booking.Id;
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            Assert.True(await service.CancelBookingAsync(bookingId, "participant-1", isElevated: false));
            Assert.True(await service.CancelBookingAsync(bookingId, "participant-1", isElevated: false));
        }

        await using var verificationContext = database.CreateContext();
        var history = await CreateService(verificationContext).GetUserBookingsAsync("participant-1");
        var booking = Assert.Single(history);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        var participantNotification = await verificationContext.Notifications.SingleAsync(
            n => n.UserId == "participant-1" && n.Type == NotificationType.BookingCancelled);
        Assert.Contains("Test Event", participantNotification.Message);
        var organiserNotification = await verificationContext.Notifications.SingleAsync(
            n => n.UserId == "organiser" && n.Type == NotificationType.BookingCancelled);
        Assert.Equal(database.EventId, organiserNotification.EventId);
        Assert.Contains("Test Event", organiserNotification.Message);
        Assert.Contains("participant-1", organiserNotification.Message);
        Assert.Contains($"booking #{bookingId}", organiserNotification.Message);
    }

    [Fact]
    public async Task CancelBookingAsync_PromotesOldestWaitlistedParticipant()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 1, "participant-1", "participant-2", "participant-3");
        int confirmedBookingId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            confirmedBookingId = (await service.BookEventAsync(database.EventId, "participant-1")).Booking.Id;
            await service.BookEventAsync(database.EventId, "participant-2");
            await service.BookEventAsync(database.EventId, "participant-3");
        }

        await using (var context = database.CreateContext())
        {
            await CreateService(context).CancelBookingAsync(
                confirmedBookingId, "participant-1", isElevated: false);
        }

        await using var verificationContext = database.CreateContext();
        var bookings = await verificationContext.Bookings
            .OrderBy(b => b.Id)
            .ToListAsync();

        Assert.Equal(BookingStatus.Cancelled, bookings[0].Status);
        Assert.Equal(BookingStatus.Confirmed, bookings[1].Status);
        Assert.Equal(BookingStatus.Waitlisted, bookings[2].Status);
        Assert.NotNull(await verificationContext.Attendances
            .SingleOrDefaultAsync(a => a.BookingId == bookings[1].Id));
        var notificationTypes = await verificationContext.Notifications
            .Select(n => n.Type)
            .ToListAsync();
        Assert.Contains(NotificationType.BookingCancelled, notificationTypes);
        Assert.Contains(NotificationType.WaitlistPromoted, notificationTypes);
        var organiserCapacityNotifications = await verificationContext.Notifications
            .Where(n => n.UserId == "organiser" && n.Type == NotificationType.EventAtCapacity)
            .ToListAsync();
        Assert.Equal(2, organiserCapacityNotifications.Count);
        Assert.Contains(
            organiserCapacityNotifications,
            notification => notification.Message.Contains(
                $"promoted booking was #{bookings[1].Id}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CancelBookingAsync_DoesNotPromoteWhenNoCapacityIsAvailable()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 1, "participant-1", "participant-2", "participant-3");
        int confirmedBookingId;
        int secondConfirmedBookingId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            confirmedBookingId = (await service.BookEventAsync(database.EventId, "participant-1")).Booking.Id;
            secondConfirmedBookingId = (await service.BookEventAsync(database.EventId, "participant-2")).Booking.Id;
            await service.BookEventAsync(database.EventId, "participant-3");

            var secondBooking = await context.Bookings.FindAsync(secondConfirmedBookingId);
            secondBooking!.Status = BookingStatus.Confirmed;
            await context.SaveChangesAsync();

            await service.CancelBookingAsync(confirmedBookingId, "participant-1", isElevated: false);
        }

        await using var verificationContext = database.CreateContext();
        Assert.Equal(
            BookingStatus.Waitlisted,
            (await verificationContext.Bookings.SingleAsync(b => b.UserId == "participant-3")).Status);
    }

    [Fact]
    public async Task GetEventBookingsAsync_ReturnsRosterAndRequiresEventOwnership()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 1, "participant-1", "participant-2", "participant-3");
        int cancelledBookingId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            await service.BookEventAsync(database.EventId, "participant-1");
            cancelledBookingId = (await service.BookEventAsync(database.EventId, "participant-2")).Booking.Id;
            await service.BookEventAsync(database.EventId, "participant-3");
            await service.CancelBookingAsync(cancelledBookingId, "participant-2", isElevated: false);
        }

        await using (var context = database.CreateContext())
        {
            var roster = (await CreateService(context).GetEventBookingsAsync(
                database.EventId, "organiser", isSuperAdmin: false)).ToList();

            Assert.Equal(3, roster.Count);
            Assert.Contains(roster, booking => booking.Status == BookingStatus.Confirmed);
            Assert.Contains(roster, booking => booking.Status == BookingStatus.Cancelled);
            Assert.Contains(roster, booking => booking.Status == BookingStatus.Waitlisted);
            await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
                CreateService(context).GetEventBookingsAsync(
                    database.EventId, "other-organiser", isSuperAdmin: false));
        }
    }

    [Fact]
    public async Task UpdateEventAsync_RejectsCapacityBelowConfirmedBookings()
    {
        await using var database = await BookingTestDatabase.CreateAsync(
            capacity: 2, "participant-1", "participant-2");
        await using var context = database.CreateContext();
        var bookingService = CreateService(context);
        await bookingService.BookEventAsync(database.EventId, "participant-1");
        await bookingService.BookEventAsync(database.EventId, "participant-2");

        var ev = await context.Events.SingleAsync(e => e.Id == database.EventId);
        var dto = new UpdateEventDto
        {
            Title = ev.Title,
            Description = ev.Description,
            CategoryId = ev.CategoryId,
            StartDate = ev.StartDate,
            EndDate = ev.EndDate,
            Location = ev.Location,
            Capacity = 1
        };
        var eventService = new EventService(context, new NotificationService(context));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            eventService.UpdateEventAsync(database.EventId, dto, "organiser", isSuperAdmin: false));
    }

    [Fact]
    public async Task BookEventAsync_ConcurrentRequestsNeverExceedCapacity()
    {
        var participantIds = Enumerable.Range(1, 6).Select(i => $"participant-{i}").ToArray();
        await using var database = await BookingTestDatabase.CreateAsync(capacity: 2, participantIds);

        var results = await Task.WhenAll(participantIds.Select(async participantId =>
        {
            await using var context = database.CreateContext();
            return await CreateService(context).BookEventAsync(database.EventId, participantId);
        }));

        Assert.Equal(2, results.Count(result => result.Booking.Status == BookingStatus.Confirmed));
        Assert.Equal(4, results.Count(result => result.Booking.Status == BookingStatus.Waitlisted));

        await using var verificationContext = database.CreateContext();
        Assert.Equal(2, await verificationContext.Bookings.CountAsync(
            b => b.EventId == database.EventId && b.Status == BookingStatus.Confirmed));
    }

    [Fact]
    public async Task BookEventAsync_ConcurrentDuplicateRequestsCreateOnlyOneActiveBooking()
    {
        await using var database = await BookingTestDatabase.CreateAsync(capacity: 2, "participant-1");

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var context = database.CreateContext();
            try
            {
                await CreateService(context).BookEventAsync(database.EventId, "participant-1");
                return true;
            }
            catch (BookingConflictException)
            {
                return false;
            }
        }));

        Assert.Single(outcomes, created => created);
        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Bookings.CountAsync(
            b => b.EventId == database.EventId && b.UserId == "participant-1"
                && b.Status != BookingStatus.Cancelled));
    }

    private static BookingService CreateService(ApplicationDbContext context) =>
        new(context, new NotificationService(context));

    private sealed class BookingTestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;
        private readonly DbContextOptions<ApplicationDbContext> _options;

        private BookingTestDatabase(string[] participantIds)
        {
            _databasePath = Path.Combine(Path.GetTempPath(), $"booking-tests-{Guid.NewGuid():N}.db");
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={_databasePath};Default Timeout=30")
                .Options;
        }

        public int EventId { get; private set; }

        public static async Task<BookingTestDatabase> CreateAsync(int capacity, params string[] participantIds)
        {
            var database = new BookingTestDatabase(participantIds);
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();

            var organiser = CreateUser("organiser");
            var participants = participantIds.Select(CreateUser).ToList();
            var category = new Category { Name = $"Category-{Guid.NewGuid():N}" };

            context.Users.AddRange(organiser);
            context.Users.AddRange(participants);
            context.Categories.Add(category);
            context.Events.Add(new Event
            {
                Title = "Test Event",
                Description = "Booking test event",
                Category = category,
                OrganiserId = organiser.Id,
                StartDate = DateTime.UtcNow.AddDays(2),
                EndDate = DateTime.UtcNow.AddDays(2).AddHours(1),
                Location = "Test venue",
                Capacity = capacity,
                Status = EventStatus.Published
            });

            await context.SaveChangesAsync();
            database.EventId = await context.Events.Select(e => e.Id).SingleAsync();
            return database;
        }

        public ApplicationDbContext CreateContext() => new(_options);

        public ValueTask DisposeAsync()
        {
            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }

            return ValueTask.CompletedTask;
        }

        private static ApplicationUser CreateUser(string id) =>
            new()
            {
                Id = id,
                UserName = $"{id}@example.test",
                Email = $"{id}@example.test",
                FullName = id,
                IsActive = true
            };
    }
}
