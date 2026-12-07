using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ProjectKakel.Services;

namespace ProjectKakel.Filters
{
    /// <summary>
    /// Enforces request idempotency for money-moving POST endpoints using either the
    /// 'Idempotency-Key' HTTP header or an 'idempotencyKey' form field.
    /// Prevents double-spend on rapid double-clicks or network retries.
    /// </summary>
    public class IdempotencyActionFilter : IAsyncActionFilter
    {
        private readonly IIdempotencyService _idempotencyService;
        private readonly ILogger<IdempotencyActionFilter> _logger;

        public IdempotencyActionFilter(
            IIdempotencyService idempotencyService,
            ILogger<IdempotencyActionFilter> logger)
        {
            _idempotencyService = idempotencyService;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var request = context.HttpContext.Request;
            var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);

            string? key = request.Headers["Idempotency-Key"].FirstOrDefault()
                       ?? request.Headers["X-Idempotency-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(key) && request.HasFormContentType)
            {
                var form = await request.ReadFormAsync();
                key = form["idempotencyKey"].FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(userId))
            {
                await next();
                return;
            }

            var scopedKey = $"{request.Path}:{key.Trim()}";
            var existing = await _idempotencyService.GetExistingResultAsync(userId, scopedKey);
            if (existing != null)
            {
                _logger.LogInformation("Duplicate idempotent request blocked for user {UserId} on {Path}", userId, request.Path);

                if (context.Controller is Controller controller)
                {
                    controller.TempData["StatusMessage"] = "Duplicate submission detected — your previous request was already processed.";
                    var redirectTarget = !string.IsNullOrEmpty(existing.Body) ? existing.Body : request.Headers.Referer.FirstOrDefault() ?? "/";
                    context.Result = new RedirectResult(redirectTarget);
                }
                else
                {
                    context.Result = new StatusCodeResult(existing.StatusCode);
                }
                return;
            }

            var executed = await next();
            if (executed.Exception == null)
            {
                int statusCode = StatusCodes.Status200OK;
                string? location = null;

                if (executed.Result is RedirectToActionResult redirectAction)
                {
                    statusCode = StatusCodes.Status302Found;
                    location = redirectAction.ActionName;
                }
                else if (executed.Result is RedirectResult redirect)
                {
                    statusCode = StatusCodes.Status302Found;
                    location = redirect.Url;
                }
                else if (executed.Result is StatusCodeResult sc)
                {
                    statusCode = sc.StatusCode;
                }

                await _idempotencyService.RecordAsync(userId, scopedKey, statusCode, location);
            }
        }
    }
}
