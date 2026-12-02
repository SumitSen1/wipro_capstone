using System.Reflection;
using EventManagement.API.Controllers;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Tests;

public class AttendanceServiceTests
{
    [Fact]
    public async Task MarkAttendanceAsync_UpdatesOneRecordForPresentAndAbsent()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var service = new AttendanceService(context);
        var bookingId = database.BookingIds[0];

        var present = await service.MarkAttendanceAsync(
            database.EventId, bookingId, "organiser", isSuperAdmin: false, isPresent: true);
        var absent = await service.MarkAttendanceAsync(
            database.EventId, bookingId, "organiser", isSuperAdmin: false, isPresent: false);
        var presentAgain = await service.MarkAttendanceAsync(
            database.EventId, bookingId, "organiser", isSuperAdmin: false, isPresent: true);

        Assert.True(present.IsPresent);
        Assert.False(absent.IsPresent);
        Assert.NotNull(absent.MarkedAt);
        Assert.True(presentAgain.IsPresent);
        Assert.NotNull(presentAgain.MarkedAt);
        Assert.Equal(1, await context.Attendances.CountAsync(a => a.BookingId == bookingId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MarkAttendanceAsync_ResetsPresentOrAbsentToUnmarked(bool initialState)
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var service = new AttendanceService(context);
        var bookingId = database.BookingIds[0];

        await service.MarkAttendanceAsync(
            database.EventId, bookingId, "organiser", isSuperAdmin: false, isPresent: initialState);
        var reset = await service.MarkAttendanceAsync(
            database.EventId, bookingId, "organiser", isSuperAdmin: false, isPresent: null);

        Assert.Null(reset.IsPresent);
        Assert.Null(reset.MarkedAt);
        var attendance = await context.Attendances.SingleAsync(a => a.BookingId == bookingId);
        Assert.False(attendance.IsPresent);
        Assert.Null(attendance.MarkedAt);
        Assert.Equal(1, await context.Bookings.CountAsync(b => b.Id == bookingId));
    }

    [Fact]
    public async Task MarkAttendanceAsync_RejectsNonOwnerAndWaitlistedBooking()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(
            BookingStatus.Confirmed, BookingStatus.Waitlisted);
        await using var context = database.CreateContext();
        var service = new AttendanceService(context);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.MarkAttendanceAsync(
                database.EventId, database.BookingIds[0], "other-organiser", isSuperAdmin: false, isPresent: true));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.MarkAttendanceAsync(
                database.EventId, database.BookingIds[1], "organiser", isSuperAdmin: false, isPresent: true));
    }

    [Fact]
    public async Task GetParticipantHistoryAsync_ReturnsOnlyConfirmedBookingsForThatParticipant()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(
            BookingStatus.Confirmed, BookingStatus.Waitlisted, BookingStatus.Confirmed);
        await using var context = database.CreateContext();

        var history = await new AttendanceService(context).GetParticipantHistoryAsync("participant-1");

        var record = Assert.Single(history);
        Assert.Equal(database.BookingIds[0], record.BookingId);
        Assert.Equal(database.EventId, record.EventId);
    }

    [Fact]
    public async Task GetParticipantHistoryAsync_IdentifiesCancelledEvents()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var ev = await context.Events.SingleAsync(e => e.Id == database.EventId);
        ev.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var history = await new AttendanceService(context).GetParticipantHistoryAsync("participant-1");

        var record = Assert.Single(history);
        Assert.True(record.IsEventCancelled);
        Assert.Null(record.IsPresent);
    }

    [Fact]
    public async Task GetEventReportAsync_ReturnsCountsAndRequiresOwnershipUnlessAdmin()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(
            BookingStatus.Confirmed, BookingStatus.Confirmed, BookingStatus.Confirmed, BookingStatus.Waitlisted);
        await using var context = database.CreateContext();
        var service = new AttendanceService(context);
        await service.MarkAttendanceAsync(
            database.EventId, database.BookingIds[0], "organiser", isSuperAdmin: false, isPresent: true);
        await service.MarkAttendanceAsync(
            database.EventId, database.BookingIds[1], "organiser", isSuperAdmin: false, isPresent: false);

        var report = await service.GetEventReportAsync(database.EventId, "organiser", isSuperAdmin: false);
        var adminReport = await service.GetEventReportAsync(database.EventId, "admin", isSuperAdmin: true);

        Assert.Equal(3, report.TotalParticipants);
        Assert.Equal(1, report.PresentCount);
        Assert.Equal(1, report.AbsentCount);
        Assert.Equal(1, report.UnmarkedCount);
        Assert.Equal(report.TotalParticipants, adminReport.TotalParticipants);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetEventReportAsync(database.EventId, "other-organiser", isSuperAdmin: false));
    }

    [Fact]
    public async Task MarkAttendanceAsync_RejectsCancelledEvents()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var ev = await context.Events.SingleAsync(e => e.Id == database.EventId);
        ev.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new AttendanceService(context).MarkAttendanceAsync(
                database.EventId, database.BookingIds[0], "organiser", isSuperAdmin: false, isPresent: true));

        Assert.Empty(await context.Attendances.ToListAsync());
    }

    [Fact]
    public async Task GetEventReportAsync_CancelledEventDoesNotCountPresentOrAbsent()
    {
        await using var database = await AttendanceTestDatabase.CreateAsync(BookingStatus.Confirmed);
        await using var context = database.CreateContext();
        var service = new AttendanceService(context);
        await service.MarkAttendanceAsync(
            database.EventId, database.BookingIds[0], "organiser", isSuperAdmin: false, isPresent: false);

        var ev = await context.Events.SingleAsync(e => e.Id == database.EventId);
        ev.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var report = await service.GetEventReportAsync(database.EventId, "organiser", isSuperAdmin: false);

        Assert.True(report.IsEventCancelled);
        Assert.Equal(0, report.PresentCount);
        Assert.Equal(0, report.AbsentCount);
        Assert.Equal(0, report.UnmarkedCount);
        Assert.True(Assert.Single(report.Participants).IsEventCancelled);
    }

    [Fact]
    public void MarkAttendanceEndpoint_RequiresOrganiserOrSuperAdminRole()
    {
        var authorization = typeof(AttendanceController)
            .GetMethod(nameof(AttendanceController.MarkAttendance))!
            .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorization);
        var roles = authorization.Roles!.Split(',', StringSplitOptions.TrimEntries);
        Assert.Contains(UserRoles.EventOrganiser, roles);
        Assert.Contains(UserRoles.SuperAdmin, roles);
        Assert.DoesNotContain(UserRoles.Participant, roles);
    }

    private sealed class AttendanceTestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;
        private readonly DbContextOptions<ApplicationDbContext> _options;

        private AttendanceTestDatabase()
        {
            _databasePath = Path.Combine(Path.GetTempPath(), $"attendance-tests-{Guid.NewGuid():N}.db");
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={_databasePath};Default Timeout=30")
                .Options;
        }

        public int EventId { get; private set; }
        public List<int> BookingIds { get; } = [];

        public static async Task<AttendanceTestDatabase> CreateAsync(params BookingStatus[] statuses)
        {
            var database = new AttendanceTestDatabase();
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();

            var organiser = CreateUser("organiser");
            context.Users.AddRange(
                organiser,
                CreateUser("other-organiser"),
                CreateUser("admin"));
            var participants = Enumerable.Range(1, statuses.Length)
                .Select(i => CreateUser($"participant-{i}"))
                .ToArray();
            context.Users.AddRange(participants);
            var category = new EventManagement.Domain.Entities.Category
            {
                Name = $"Category-{Guid.NewGuid():N}"
            };
            context.Categories.Add(category);
            var ev = new EventManagement.Domain.Entities.Event
            {
                Title = "Attendance Test Event",
                Description = "Attendance test event",
                Category = category,
                OrganiserId = organiser.Id,
                StartDate = DateTime.UtcNow.AddDays(2),
                EndDate = DateTime.UtcNow.AddDays(2).AddHours(1),
                Location = "Test venue",
                Capacity = statuses.Count(status => status == BookingStatus.Confirmed),
                Status = EventStatus.Published
            };
            context.Events.Add(ev);
            await context.SaveChangesAsync();

            context.Bookings.AddRange(statuses.Select((status, index) => new Domain.Entities.Booking
            {
                EventId = ev.Id,
                UserId = participants[index].Id,
                BookingDate = DateTime.UtcNow.AddMinutes(index),
                Status = status
            }));
            await context.SaveChangesAsync();
            database.EventId = ev.Id;
            database.BookingIds.AddRange(await context.Bookings
                .OrderBy(b => b.Id)
                .Select(b => b.Id)
                .ToListAsync());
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

        private static EventManagement.Domain.Entities.ApplicationUser CreateUser(string id) =>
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
