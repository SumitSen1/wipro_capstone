using EventManagement.Application.Interfaces;

namespace EventManagement.API.BackgroundServices;

public sealed class EventReminderBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EventReminderBackgroundService> _logger;

    public EventReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<EventReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
                var createdCount = await notificationService.CreateUpcomingEventRemindersAsync(DateTime.UtcNow);
                if (createdCount > 0)
                {
                    _logger.LogInformation("Created {Count} event reminder notifications.", createdCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create upcoming event reminders.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
