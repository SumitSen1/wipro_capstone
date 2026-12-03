using EventManagement.Application.DTOs.Notifications;
using EventManagement.Application.Exceptions;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventManagement.Tests;

public class SqlServerBookingIntegrationTests
{
    [SqlServerIntegrationFact]
    public async Task ConcurrentBookingsForFinalSeat_ConfirmOneAndWaitlistTheOther()
    {
        await using var database = await SqlServerBookingTestDatabase.CreateAsync(capacity: 1, participantCount: 2);

        var results = await Task.WhenAll(database.ParticipantIds.Select(async participantId =>
        {
            await using var context = database.CreateContext();
            return await CreateService(context).BookEventAsync(database.EventId, participantId);
        }));

        Assert.Single(results, result => result.Booking.Status == BookingStatus.Confirmed);
        Assert.Single(results, result => result.Booking.Status == BookingStatus.Waitlisted);

        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Bookings.CountAsync(
            booking => booking.EventId == database.EventId && booking.Status == BookingStatus.Confirmed));
    }

    [SqlServerIntegrationFact]
    public async Task ConcurrentDuplicateBookings_CreateOnlyOneActiveBooking()
    {
        await using var database = await SqlServerBookingTestDatabase.CreateAsync(capacity: 2, participantCount: 1);
        var participantId = database.ParticipantIds[0];

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var context = database.CreateContext();
            try
            {
                await CreateService(context).BookEventAsync(database.EventId, participantId);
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
            booking => booking.EventId == database.EventId
                && booking.UserId == participantId
                && booking.Status != BookingStatus.Cancelled));
    }

    [SqlServerIntegrationFact]
    public async Task CancellingConfirmedBooking_PromotesOldestWaitlistedParticipant()
    {
        await using var database = await SqlServerBookingTestDatabase.CreateAsync(capacity: 1, participantCount: 3);
        int confirmedBookingId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            confirmedBookingId = (await service.BookEventAsync(
                database.EventId, database.ParticipantIds[0])).Booking.Id;
            await service.BookEventAsync(database.EventId, database.ParticipantIds[1]);
            await service.BookEventAsync(database.EventId, database.ParticipantIds[2]);
        }

        await using (var context = database.CreateContext())
        {
            await CreateService(context).CancelBookingAsync(
                confirmedBookingId, database.ParticipantIds[0], isElevated: false);
        }

        await using var verificationContext = database.CreateContext();
        Assert.Equal(
            BookingStatus.Confirmed,
            await verificationContext.Bookings
                .Where(booking => booking.EventId == database.EventId
                    && booking.UserId == database.ParticipantIds[1])
                .Select(booking => booking.Status)
                .SingleAsync());
        Assert.Equal(
            BookingStatus.Waitlisted,
            await verificationContext.Bookings
                .Where(booking => booking.EventId == database.EventId
                    && booking.UserId == database.ParticipantIds[2])
                .Select(booking => booking.Status)
                .SingleAsync());
    }

    [SqlServerIntegrationFact]
    public async Task ConcurrentCancellationAndBooking_DoNotExceedCapacity()
    {
        await using var database = await SqlServerBookingTestDatabase.CreateAsync(capacity: 1, participantCount: 3);
        int confirmedBookingId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            confirmedBookingId = (await service.BookEventAsync(
                database.EventId, database.ParticipantIds[0])).Booking.Id;
            await service.BookEventAsync(database.EventId, database.ParticipantIds[1]);
        }

        await Task.WhenAll(
            Task.Run(async () =>
            {
                await using var context = database.CreateContext();
                await CreateService(context).CancelBookingAsync(
                    confirmedBookingId, database.ParticipantIds[0], isElevated: false);
            }),
            Task.Run(async () =>
            {
                await using var context = database.CreateContext();
                await CreateService(context).BookEventAsync(
                    database.EventId, database.ParticipantIds[2]);
            }));

        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Bookings.CountAsync(
            booking => booking.EventId == database.EventId && booking.Status == BookingStatus.Confirmed));
    }

    [SqlServerIntegrationFact]
    public async Task BookingFailure_RollsBackBookingAndAttendance()
    {
        await using var database = await SqlServerBookingTestDatabase.CreateAsync(capacity: 1, participantCount: 1);
        await using (var context = database.CreateContext())
        {
            var service = new BookingService(context, new ThrowingNotificationService());
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.BookEventAsync(database.EventId, database.ParticipantIds[0]));
        }

        await using var verificationContext = database.CreateContext();
        Assert.Equal(0, await verificationContext.Bookings.CountAsync(
            booking => booking.EventId == database.EventId));
        Assert.Equal(0, await verificationContext.Attendances.CountAsync(
            attendance => attendance.Booking!.EventId == database.EventId));
    }

    private static BookingService CreateService(ApplicationDbContext context) =>
        new(context, new NotificationService(context));

    private sealed class ThrowingNotificationService : INotificationService
    {
        public Task<NotificationDto> CreateNotificationAsync(
            string userId,
            string message,
            NotificationType type = NotificationType.General,
            int? eventId = null) =>
            throw new InvalidOperationException("Intentional notification failure for rollback verification.");

        public Task<IEnumerable<NotificationDto>> GetUserNotificationsAsync(string userId) =>
            throw new NotSupportedException();

        public Task<bool> MarkAsReadAsync(int notificationId, string userId) =>
            throw new NotSupportedException();

        public Task<bool> MarkAllAsReadAsync(string userId) =>
            throw new NotSupportedException();

        public Task<int> GetUnreadCountAsync(string userId) =>
            throw new NotSupportedException();

        public Task<int> CreateUpcomingEventRemindersAsync(DateTime currentTimeUtc) =>
            throw new NotSupportedException();
    }

    private sealed class SqlServerBookingTestDatabase : IAsyncDisposable
    {
        private const string ConnectionEnvironmentVariable = "EVENT_MANAGEMENT_SQLSERVER_TEST_CONNECTION";
        private const string RequiredDatabaseName = "EventManagement_DisposableTests";
        private readonly DbContextOptions<ApplicationDbContext> _options;
        private readonly string _categoryName;
        private readonly string _organiserId;

        private SqlServerBookingTestDatabase(string connectionString, string[] participantIds)
        {
            var connectionStringBuilder = new SqlConnectionStringBuilder(connectionString);
            if (!string.Equals(
                    connectionStringBuilder.InitialCatalog,
                    RequiredDatabaseName,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"SQL Server booking tests require a disposable database named '{RequiredDatabaseName}'.");
            }

            var migrationsAssembly = "EventManagement.Infrastructure.SqlServerMigrations";
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connectionString, sqlServer => sqlServer.MigrationsAssembly(migrationsAssembly))
                .Options;

            var id = Guid.NewGuid().ToString("N");
            _categoryName = $"SqlServer-{id}";
            _organiserId = $"sqlserver-organiser-{id}";
            ParticipantIds = participantIds;
        }

        public int EventId { get; private set; }
        public string[] ParticipantIds { get; }

        public static async Task<SqlServerBookingTestDatabase> CreateAsync(int capacity, int participantCount)
        {
            var connectionString = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"Set {ConnectionEnvironmentVariable} to run SQL Server integration tests.");
            }

            var participantIds = Enumerable.Range(0, participantCount)
                .Select(_ => $"sqlserver-participant-{Guid.NewGuid():N}")
                .ToArray();
            var database = new SqlServerBookingTestDatabase(connectionString, participantIds);

            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();

            context.Users.Add(CreateUser(database._organiserId));
            context.Users.AddRange(participantIds.Select(CreateUser));

            var category = new Category { Name = database._categoryName };
            context.Categories.Add(category);
            context.Events.Add(new Event
            {
                Title = "SQL Server booking integration test",
                Description = "Disposable SQL Server integration test fixture.",
                Category = category,
                OrganiserId = database._organiserId,
                StartDate = DateTime.UtcNow.AddDays(2),
                EndDate = DateTime.UtcNow.AddDays(2).AddHours(1),
                Location = "Test venue",
                Capacity = capacity,
                Status = EventStatus.Published
            });

            await context.SaveChangesAsync();
            database.EventId = await context.Events
                .Where(eventItem => eventItem.CategoryId == category.Id)
                .Select(eventItem => eventItem.Id)
                .SingleAsync();
            return database;
        }

        public ApplicationDbContext CreateContext() => new(_options);

        public async ValueTask DisposeAsync()
        {
            await using var context = CreateContext();
            var eventItem = await context.Events.SingleOrDefaultAsync(item => item.Id == EventId);
            if (eventItem is not null)
            {
                context.Events.Remove(eventItem);
            }

            var category = await context.Categories.SingleOrDefaultAsync(item => item.Name == _categoryName);
            if (category is not null)
            {
                context.Categories.Remove(category);
            }

            var userIds = ParticipantIds.Append(_organiserId).ToArray();
            var users = await context.Users.Where(user => userIds.Contains(user.Id)).ToListAsync();
            context.Users.RemoveRange(users);
            await context.SaveChangesAsync();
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

    private sealed class SqlServerIntegrationFactAttribute : FactAttribute
    {
        public SqlServerIntegrationFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable("EVENT_MANAGEMENT_SQLSERVER_TEST_CONNECTION")))
            {
                Skip = "SQL Server integration tests require a disposable SQL Server database.";
            }
        }
    }
}
