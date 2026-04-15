using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectKakel.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        public string? UserId { get; set; }
        public string? Action { get; set; }
        public string? Description { get; set; }
        public DateTime Timestamp { get; set; }
        public string? IpAddress { get; set; }
        
        // Automated tracking fields
        public string? TableName { get; set; }
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
        public string? AffectedColumns { get; set; }
        public string? PrimaryKey { get; set; }

        // Navigation properties
        public virtual ApplicationUser? User { get; set; }
    }

    public class AuditEntry
    {
        public AuditEntry(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
        {
            Entry = entry;
        }

        public Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry { get; }
        public string? UserId { get; set; }
        public string? TableName { get; set; }
        public string? Action { get; set; }
        public List<string> ChangedColumns { get; } = new List<string>();
        public Dictionary<string, object?> KeyValues { get; } = new Dictionary<string, object?>();
        public Dictionary<string, object?> OldValues { get; } = new Dictionary<string, object?>();
        public Dictionary<string, object?> NewValues { get; } = new Dictionary<string, object?>();
        public List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry> TemporaryProperties { get; } = new();

        public bool HasTemporaryProperties => TemporaryProperties.Any();

        public AuditLog ToAudit()
        {
            var audit = new AuditLog();
            audit.UserId = UserId;
            audit.Action = Action;
            audit.TableName = TableName;
            audit.Timestamp = DateTime.UtcNow;
            audit.PrimaryKey = System.Text.Json.JsonSerializer.Serialize(KeyValues);
            audit.OldValues = OldValues.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(OldValues);
            audit.NewValues = NewValues.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(NewValues);
            audit.AffectedColumns = ChangedColumns.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(ChangedColumns);
            
            // Create a helpful description for automated logs
            if (string.IsNullOrEmpty(audit.Action))
            {
               audit.Action = "System Data Change";
            }
            audit.Description = $"Automated Audit: {Action} on {TableName}. Changed Columns: {string.Join(", ", ChangedColumns)}";
            
            return audit;
        }
    }
}
