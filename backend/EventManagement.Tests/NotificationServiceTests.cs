using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Tests;

public class NotificationServiceTests
{
    [Fact]
    public async Task CreateUpcomingEventRemindersAsync_CreatesBothSchedulesOnce()
    {
        var eventStart = DateTime.UtcNow.AddHours(24);
        await using var database = await NotificationTestDatabase.CreateAsync(
            eventStart, BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var service = new NotificationService(context);

        Assert.Equal(1, await service.CreateUpcomingEventRemindersAsync(eventStart.AddHours(-24)));
        Assert.Equal(1, await service.CreateUpcomingEventRemindersAsync(eventStart.AddHours(-1)));
        Assert.Equal(0, await service.CreateUpcomingEventRemindersAsync(eventStart.AddHours(-24)));
        Assert.Equal(0, await service.CreateUpcomingEventRemindersAsync(eventStart.AddHours(-1)));

        var types = await context.Notifications
            .OrderBy(n => n.Type)
            .Select(n => n.Type)
            .ToListAsync();

        Assert.Equal(
            new[] { NotificationType.EventReminder24Hours, NotificationType.EventReminder1Hour },
            types);
    }

    [Fact]
    public async Task EventCancellation_NotifiesActiveParticipantsOnlyOnce()
    {
        await using var database = await NotificationTestDatabase.CreateAsync(
            DateTime.UtcNow.AddDays(2),
            BookingStatus.Confirmed,
            BookingStatus.Waitlisted,
            BookingStatus.Cancelled);
        await using var context = database.CreateContext();
        var notificationService = new NotificationService(context);
        var eventService = new EventService(context, notificationService);

        await eventService.CancelEventAsync(database.EventId, "organiser", isSuperAdmin: false);
        await eventService.CancelEventAsync(database.EventId, "organiser", isSuperAdmin: false);

        var notifications = await context.Notifications
            .OrderBy(n => n.UserId)
            .ToListAsync();

        Assert.Equal(2, notifications.Count);
        Assert.All(notifications, notification =>
        {
            Assert.Equal(NotificationType.EventCancelled, notification.Type);
            Assert.Equal(database.EventId, notification.EventId);
        });
        Assert.DoesNotContain(notifications, notification => notification.UserId == "participant-3");
    }

    [Fact]
    public async Task EventCancellation_BySuperAdminNotifiesOrganiserAndActiveParticipantsOnce()
    {
        await using var database = await NotificationTestDatabase.CreateAsync(
            DateTime.UtcNow.AddDays(2),
            BookingStatus.Confirmed,
            BookingStatus.Waitlisted,
            BookingStatus.Cancelled);
        await using var context = database.CreateContext();
        var eventService = new EventService(context, new NotificationService(context));

        await eventService.CancelEventAsync(database.EventId, "super-admin", isSuperAdmin: true);
        await eventService.CancelEventAsync(database.EventId, "super-admin", isSuperAdmin: true);

        var notifications = await context.Notifications
            .OrderBy(notification => notification.UserId)
            .ToListAsync();
        var organiserNotification = Assert.Single(
            notifications,
            notification => notification.UserId == "organiser");

        Assert.Equal(NotificationType.EventCancelled, organiserNotification.Type);
        Assert.Equal(database.EventId, organiserNotification.EventId);
        Assert.Contains("Notification Test Event", organiserNotification.Message);
        Assert.Contains("Super Admin", organiserNotification.Message);
        Assert.Contains("2 active participant bookings", organiserNotification.Message);

        var participantNotifications = notifications
            .Where(notification => notification.UserId.StartsWith("participant-", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(2, participantNotifications.Count);
        Assert.All(participantNotifications, notification =>
        {
            Assert.Equal(NotificationType.EventCancelled, notification.Type);
            Assert.Equal(database.EventId, notification.EventId);
            Assert.Contains("Notification Test Event", notification.Message);
        });
        Assert.DoesNotContain(notifications, notification => notification.UserId == "participant-3");
    }

    [Fact]
    public async Task MarkAsReadAsync_OnlyUpdatesTheOwningUsersNotification()
    {
        await using var database = await NotificationTestDatabase.CreateAsync(DateTime.UtcNow.AddDays(2));
        await using var context = database.CreateContext();
        var service = new NotificationService(context);

        var first = await service.CreateNotificationAsync("participant-1", "First");
        var second = await service.CreateNotificationAsync("participant-2", "Second");

        Assert.False(await service.MarkAsReadAsync(second.Id, "participant-1"));
        Assert.Equal(1, await service.GetUnreadCountAsync("participant-1"));
        Assert.True(await service.MarkAsReadAsync(first.Id, "participant-1"));
        Assert.Equal(0, await service.GetUnreadCountAsync("participant-1"));
        Assert.Equal(1, await service.GetUnreadCountAsync("participant-2"));
    }

    [Fact]
    public async Task MarkAllAsReadAsync_UpdatesOnlyTheOwningUsersUnreadNotifications()
    {
        await using var database = await NotificationTestDatabase.CreateAsync(DateTime.UtcNow.AddDays(2));
        await using var context = database.CreateContext();
        var service = new NotificationService(context);

        await service.CreateNotificationAsync("participant-1", "First");
        await service.CreateNotificationAsync("participant-1", "Second");
        await service.CreateNotificationAsync("participant-2", "Other user");

        Assert.True(await service.MarkAllAsReadAsync("participant-1"));

        Assert.Equal(0, await service.GetUnreadCountAsync("participant-1"));
        Assert.Equal(1, await service.GetUnreadCountAsync("participant-2"));
        Assert.All(
            await context.Notifications.Where(n => n.UserId == "participant-1").ToListAsync(),
            notification => Assert.True(notification.IsRead));
    }

    private sealed class NotificationTestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;
        private readonly DbContextOptions<ApplicationDbContext> _options;

        private NotificationTestDatabase()
        {
            _databasePath = Path.Combine(Path.GetTempPath(), $"notification-tests-{Guid.NewGuid():N}.db");
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={_databasePath};Default Timeout=30")
                .Options;
        }

        public int EventId { get; private set; }

        public static async Task<NotificationTestDatabase> CreateAsync(
            DateTime eventStart,
            params BookingStatus[] bookingStatuses)
        {
            var database = new NotificationTestDatabase();
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();

            var organiser = CreateUser("organiser");
            var participants = Enumerable.Range(1, 3).Select(i => CreateUser($"participant-{i}")).ToArray();
            var category = new Category { Name = $"Category-{Guid.NewGuid():N}" };
            context.Users.Add(organiser);
            context.Users.AddRange(participants);
            context.Categories.Add(category);
            var ev = new Event
            {
                Title = "Notification Test Event",
                Description = "Notification test event",
                Category = category,
                OrganiserId = organiser.Id,
                StartDate = eventStart,
                EndDate = eventStart.AddHours(1),
                Location = "Test venue",
                Capacity = 10,
                Status = EventStatus.Published
            };
            context.Events.Add(ev);
            await context.SaveChangesAsync();

            context.Bookings.AddRange(bookingStatuses.Select((status, index) => new Booking
            {
                EventId = ev.Id,
                UserId = participants[index].Id,
                BookingDate = DateTime.UtcNow.AddMinutes(index),
                Status = status
            }));
            await context.SaveChangesAsync();
            database.EventId = ev.Id;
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
