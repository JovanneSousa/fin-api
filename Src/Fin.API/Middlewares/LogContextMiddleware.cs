using System.Security.Claims;
using System.Text.RegularExpressions;
using Serilog.Context;

namespace Fin.API.Middlewares
{
    public partial class CorrelationIdMiddleware
    {
        public const string CorrelationHeader = "X-Correlation-Id";
        private readonly RequestDelegate _next;

        [GeneratedRegex("^[a-zA-Z0-9._-]{1,64}$", RegexOptions.Compiled)]
        private static partial Regex ValidCorrelationIdRegex();

        public CorrelationIdMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var incoming = context.Request.Headers[CorrelationHeader].FirstOrDefault()?.Trim();
            var correlationId = !string.IsNullOrEmpty(incoming) && ValidCorrelationIdRegex().IsMatch(incoming)
                ? incoming
                : context.TraceIdentifier;

            context.TraceIdentifier = correlationId;

            context.Response.OnStarting(() =>
            {
                context.Response.Headers[CorrelationHeader] = correlationId;
                return Task.CompletedTask;
            });

            using (LogContext.PushProperty("TraceId", correlationId))
            {
                await _next(context);
            }
        }
    }

    public class UserLogContextMiddleware
    {
        private readonly RequestDelegate _next;

        public UserLogContextMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var userId = context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                         ?? context.User?.FindFirstValue("sub");

            if (!string.IsNullOrWhiteSpace(userId))
            {
                using (LogContext.PushProperty("UserId", userId))
                {
                    await _next(context);
                }

                return;
            }

            await _next(context);
        }
    }
}
