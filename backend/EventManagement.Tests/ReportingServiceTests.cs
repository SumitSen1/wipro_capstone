using EventManagement.Application.DTOs.Reports;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Tests;

public class ReportingServiceTests
{
    [Fact]
    public async Task GetEventAggregateAsync_CountsEventsAndBookingsWithinDateRange()
    {
        await using var database = await ReportingTestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var service = new ReportingService(context);

        var allEvents = await service.GetEventAggregateAsync(new ReportQueryParameters());
        var oneEvent = await service.GetEventAggregateAsync(new ReportQueryParameters
        {
            FromDate = database.FirstEventStart,
            ToDate = database.FirstEventStart
        });

        Assert.Equal(2, allEvents.TotalEvents);
        Assert.Equal(1, allEvents.PublishedEvents);
        Assert.Equal(1, allEvents.CompletedEvents);
        Assert.Equal(3, allEvents.ConfirmedBookings);
        Assert.Equal(1, allEvents.WaitlistedBookings);
        Assert.Equal(2, allEvents.EventsByCategory.Count);
        Assert.Equal(1, oneEvent.TotalEvents);
        Assert.Equal(2, oneEvent.ConfirmedBookings);
        Assert.Equal(1, oneEvent.WaitlistedBookings);
    }

    [Fact]
    public async Task GetAttendanceAggregateAsync_DistinguishesPresentAbsentAndUnmarked()
    {
        await using var database = await ReportingTestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var report = await new ReportingService(context)
            .GetAttendanceAggregateAsync(new ReportQueryParameters());

        Assert.Equal(2, report.TotalEvents);
        Assert.Equal(3, report.TotalParticipants);
        Assert.Equal(1, report.PresentCount);
        Assert.Equal(1, report.AbsentCount);
        Assert.Equal(1, report.UnmarkedCount);
        Assert.Equal(2, report.Events.Count);
    }

    [Fact]
    public async Task GetAttendanceAggregateAsync_ExcludesCancelledEventsFromAttendanceCounts()
    {
        await using var database = await ReportingTestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var cancelledEvent = await context.Events
            .SingleAsync(eventItem => eventItem.Title == "Published report event");
        cancelledEvent.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var report = await new ReportingService(context)
            .GetAttendanceAggregateAsync(new ReportQueryParameters());

        Assert.Equal(1, report.TotalEvents);
        Assert.Equal(1, report.TotalParticipants);
        Assert.Equal(0, report.PresentCount);
        Assert.Equal(0, report.AbsentCount);
        Assert.Equal(1, report.UnmarkedCount);
        Assert.DoesNotContain(report.Events, eventItem => eventItem.EventTitle == "Published report event");
    }

    [Fact]
    public async Task GetEventAggregateAsync_RejectsReversedDateRange()
    {
        await using var database = await ReportingTestDatabase.CreateAsync();
        await using var context = database.CreateContext();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new ReportingService(context).GetEventAggregateAsync(new ReportQueryParameters
            {
                FromDate = database.FirstEventStart.AddDays(1),
                ToDate = database.FirstEventStart
            }));
    }

    private sealed class ReportingTestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;
        private readonly DbContextOptions<ApplicationDbContext> _options;

        private ReportingTestDatabase()
        {
            _databasePath = Path.Combine(Path.GetTempPath(), $"report-tests-{Guid.NewGuid():N}.db");
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={_databasePath};Default Timeout=30")
                .Options;
        }

        public DateTime FirstEventStart { get; private set; }

        public static async Task<ReportingTestDatabase> CreateAsync()
        {
            var database = new ReportingTestDatabase();
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();

            var organiser = CreateUser("organiser");
            var participants = Enumerable.Range(1, 4)
                .Select(index => CreateUser($"participant-{index}"))
                .ToArray();
            var firstCategory = new Category { Name = $"Category-{Guid.NewGuid():N}" };
            var secondCategory = new Category { Name = $"Category-{Guid.NewGuid():N}" };
            var firstStart = DateTime.UtcNow.Date.AddDays(10);
            var firstEvent = new Event
            {
                Title = "Published report event",
                Description = "Published event for aggregate reporting.",
                Category = firstCategory,
                OrganiserId = organiser.Id,
                StartDate = firstStart,
                EndDate = firstStart.AddHours(1),
                Location = "Report venue",
                Capacity = 2,
                Status = EventStatus.Published
            };
            var secondStart = firstStart.AddDays(1);
            var secondEvent = new Event
            {
                Title = "Completed report event",
                Description = "Completed event for aggregate reporting.",
                Category = secondCategory,
                OrganiserId = organiser.Id,
                StartDate = secondStart,
                EndDate = secondStart.AddHours(1),
                Location = "Report venue",
                Capacity = 1,
                Status = EventStatus.Completed
            };

            context.Users.AddRange(organiser);
            context.Users.AddRange(participants);
            context.Events.AddRange(firstEvent, secondEvent);
            await context.SaveChangesAsync();

            var firstPresent = new Booking
            {
                EventId = firstEvent.Id,
                UserId = participants[0].Id,
                Status = BookingStatus.Confirmed,
                BookingDate = firstStart.AddDays(-1)
            };
            var firstAbsent = new Booking
            {
                EventId = firstEvent.Id,
                UserId = participants[1].Id,
                Status = BookingStatus.Confirmed,
                BookingDate = firstStart.AddDays(-1).AddMinutes(1)
            };
            var waitlisted = new Booking
            {
                EventId = firstEvent.Id,
                UserId = participants[2].Id,
                Status = BookingStatus.Waitlisted,
                BookingDate = firstStart.AddDays(-1).AddMinutes(2)
            };
            var secondUnmarked = new Booking
            {
                EventId = secondEvent.Id,
                UserId = participants[3].Id,
                Status = BookingStatus.Confirmed,
                BookingDate = secondStart.AddDays(-1)
            };
            context.Bookings.AddRange(firstPresent, firstAbsent, waitlisted, secondUnmarked);
            await context.SaveChangesAsync();
            context.Attendances.AddRange(
                new Attendance
                {
                    BookingId = firstPresent.Id,
                    IsPresent = true,
                    MarkedAt = firstStart.AddHours(1)
                },
                new Attendance
                {
                    BookingId = firstAbsent.Id,
                    IsPresent = false,
                    MarkedAt = firstStart.AddHours(1)
                },
                new Attendance
                {
                    BookingId = secondUnmarked.Id,
                    IsPresent = false
                });
            await context.SaveChangesAsync();

            database.FirstEventStart = firstStart;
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
