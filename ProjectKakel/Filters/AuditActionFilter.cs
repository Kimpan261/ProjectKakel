using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Security.Claims;

namespace ProjectKakel.Filters
{
    /// <summary>
    /// Automatically writes an AuditLog entry (via the Outbox) for every mutating
    /// HTTP action (POST, PUT, DELETE, PATCH) on controllers decorated with this filter.
    /// Captures the authenticated user, controller/action name, IP, and timestamp.
    /// </summary>
    public class AuditActionFilter : IAsyncActionFilter
    {
        private static readonly HashSet<string> MutatingMethods =
            new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "DELETE", "PATCH" };

        private readonly IOutboxService _outbox;
        private readonly ILogger<AuditActionFilter> _logger;

        public AuditActionFilter(IOutboxService outbox, ILogger<AuditActionFilter> logger)
        {
            _outbox = outbox;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var result = await next(); // Execute the action first

            // Only audit mutating verbs on successful responses
            if (!MutatingMethods.Contains(context.HttpContext.Request.Method)) return;
            if (result.Exception != null && !result.ExceptionHandled) return;

            try
            {
                var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
                var controllerName = context.ActionDescriptor.RouteValues["controller"] ?? "Unknown";
                var actionName = context.ActionDescriptor.RouteValues["action"] ?? "Unknown";
                var ip = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var statusCode = (context.HttpContext.Response.StatusCode).ToString();

                await _outbox.PublishAsync("AuditLog", new AuditPayload(
                    userId,
                    $"{controllerName}.{actionName}",
                    $"HTTP {context.HttpContext.Request.Method} from {ip} → {statusCode}"
                ));

                // Outbox write must be flushed — use a fresh DbContext scope to save atomically
                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Never let auditing break the request
                _logger.LogWarning(ex, "Audit logging failed for this request.");
            }
        }
    }
}
