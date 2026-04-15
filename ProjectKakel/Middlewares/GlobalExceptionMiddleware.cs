using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace ProjectKakel.Middlewares
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An unhandled exception has occurred while executing the request.");
                await HandleExceptionAsync(context, ex);
            }
        }

        private static Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var env = context.RequestServices.GetRequiredService<IWebHostEnvironment>();
            var traceId = context.TraceIdentifier;

            var problem = new ProblemDetails
            {
                Status = (int)HttpStatusCode.InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = env.IsDevelopment() ? exception.Message : "Our team has been notified. Please try again later.",
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = traceId;

            // RFC 7807 requires application/problem+json
            context.Response.ContentType = "application/problem+json";
            context.Response.StatusCode = problem.Status!.Value;

            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            return context.Response.WriteAsync(JsonSerializer.Serialize(problem, options));
        }
    }
}
