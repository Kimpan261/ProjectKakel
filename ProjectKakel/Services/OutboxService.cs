using System.Text.Json;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    /// <summary>
    /// Writes domain events into the OutboxMessages table.
    /// Must be used within a controller action that calls SaveChangesAsync() afterwards,
    /// so the outbox write and the financial operation are committed atomically.
    /// </summary>
    public class OutboxService : IOutboxService
    {
        private readonly ApplicationDbContext _context;

        public OutboxService(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task PublishAsync(string type, object payload)
        {
            _context.OutboxMessages.Add(new OutboxMessage
            {
                Type = type,
                Payload = JsonSerializer.Serialize(payload),
                CreatedAt = DateTime.UtcNow
            });

            // Caller is responsible for calling SaveChangesAsync() to persist atomically.
            return Task.CompletedTask;
        }
    }
}
