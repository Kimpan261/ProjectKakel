using System.Text.Json;
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Hubs;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.BackgroundJobs
{
    /// <summary>
    /// Hangfire recurring job that polls the OutboxMessages table for unprocessed events
    /// and dispatches them (in-app notifications, SignalR broadcasts, audit logs).
    /// Runs every 30 seconds. Failed messages are retried up to 3 times.
    /// </summary>
    public class OutboxProcessorJob
    {
        private const int MaxRetries = 3;

        private readonly ApplicationDbContext _context;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly ILogger<OutboxProcessorJob> _logger;

        public OutboxProcessorJob(
            ApplicationDbContext context,
            IHubContext<NotificationHub> hubContext,
            ILogger<OutboxProcessorJob> logger)
        {
            _context = context;
            _hubContext = hubContext;
            _logger = logger;
        }

        [AutomaticRetry(Attempts = 0)] // We implement our own retry via RetryCount
        public async Task ProcessAsync()
        {
            var pending = await _context.OutboxMessages
                .Where(m => m.ProcessedAt == null && m.RetryCount < MaxRetries)
                .OrderBy(m => m.CreatedAt)
                .Take(50)
                .ToListAsync();

            if (!pending.Any()) return;

            foreach (var message in pending)
            {
                try
                {
                    await DispatchAsync(message);
                    message.ProcessedAt = DateTime.UtcNow;
                    _logger.LogInformation("Outbox message {Id} ({Type}) dispatched.", message.Id, message.Type);
                }
                catch (Exception ex)
                {
                    message.RetryCount++;
                    message.Error = ex.Message;
                    if (message.RetryCount >= MaxRetries)
                    {
                        _logger.LogCritical(ex, "Outbox message {Id} ({Type}) reached max retries and will no longer be processed. Payload: {Payload}", 
                            message.Id, message.Type, message.Payload);
                    }
                    else
                    {
                        _logger.LogWarning(ex, "Failed to dispatch outbox message {Id} (attempt {Retry}/{Max}).",
                            message.Id, message.RetryCount, MaxRetries);
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        private async Task DispatchAsync(OutboxMessage message)
        {
            switch (message.Type)
            {
                case "Notification":
                {
                    var payload = JsonSerializer.Deserialize<NotificationPayload>(message.Payload)
                        ?? throw new InvalidOperationException("Cannot deserialize NotificationPayload.");

                    _context.Notifications.Add(new Notification
                    {
                        UserId = payload.UserId,
                        Message = payload.Message,
                        Type = payload.Type
                    });
                    break;
                }
                case "Broadcast":
                {
                    var payload = JsonSerializer.Deserialize<BroadcastPayload>(message.Payload)
                        ?? throw new InvalidOperationException("Cannot deserialize BroadcastPayload.");

                    // Push real-time notification to all connected clients
                    await _hubContext.Clients.All.SendAsync("ReceiveNotification", "System", payload.Message);
                    break;
                }
                case "AuditLog":
                {
                    var payload = JsonSerializer.Deserialize<AuditPayload>(message.Payload)
                        ?? throw new InvalidOperationException("Cannot deserialize AuditPayload.");

                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = payload.UserId,
                        Action = payload.Action,
                        Description = payload.Detail,
                        Timestamp = DateTime.UtcNow
                    });
                    break;
                }
                default:
                    _logger.LogWarning("Unknown outbox message type: {Type}", message.Type);
                    break;
            }
        }
    }
}
