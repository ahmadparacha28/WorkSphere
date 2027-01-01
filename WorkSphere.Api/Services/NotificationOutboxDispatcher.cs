using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;

namespace WorkSphere.Api.Services;

public sealed class NotificationOutboxDispatcher : BackgroundService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationOutboxDispatcher> _logger;

    public NotificationOutboxDispatcher(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationOutboxDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Avoid log flooding if migration has not yet been applied
                _logger.LogDebug(ex, "Notification outbox dispatch cycle skipped due to error.");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<INotificationRealtimeDispatcher>();

        var pending = await context.NotificationOutboxMessages
            .Where(m => m.ProcessedAt == null && m.Attempts < MaxAttempts)
            .OrderBy(m => m.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
            return 0;

        var processedCount = 0;
        foreach (var message in pending)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<JsonElement>(message.PayloadJson);
                await dispatcher.DispatchAsync(
                    message.EventType,
                    message.TargetType,
                    message.TargetValue,
                    payload,
                    cancellationToken);

                message.ProcessedAt = DateTime.UtcNow;
                message.LastError = null;
                processedCount++;
            }
            catch (Exception ex)
            {
                message.Attempts++;
                message.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;

                if (message.Attempts >= MaxAttempts)
                {
                    _logger.LogError(ex, "Notification outbox message {MessageId} exceeded max retry attempts.", message.Id);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return processedCount;
    }
}
