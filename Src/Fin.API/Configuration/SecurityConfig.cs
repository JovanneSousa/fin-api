using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Fin.Domain.Models;
using Microsoft.AspNetCore.HttpOverrides;

namespace Fin.API.Configuration;

public static class SecurityConfig
{
    public static WebApplicationBuilder AddSecurityConfig(this WebApplicationBuilder builder)
    {
        var securitySettings = builder.Configuration
            .GetSection(SecuritySettings.SectionName)
            .Get<SecuritySettings>() ?? new SecuritySettings();

        builder.Services.Configure<SecuritySettings>(
            builder.Configuration.GetSection(SecuritySettings.SectionName));

        // Remove o header "Server: Kestrel" para reduzir fingerprinting e limita tamanho do payload
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB
        });

        // Restringe ForwardedHeaders apenas a proxies/redes confiáveis (evita IP spoofing e bypass de rate limit)
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = Math.Max(1, securitySettings.ForwardLimit);

            foreach (var proxy in securitySettings.TrustedProxies.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                if (IPAddress.TryParse(proxy.Trim(), out var ip))
                    options.KnownProxies.Add(ip);
            }

            foreach (var cidr in securitySettings.TrustedNetworks.Where(n => !string.IsNullOrWhiteSpace(n)))
            {
                if (System.Net.IPNetwork.TryParse(cidr.Trim(), out var network))
                    options.KnownIPNetworks.Add(network);
            }
        });

        var rl = securitySettings.RateLimiting;

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                var logger = context.HttpContext.RequestServices.GetService<ILoggerFactory>()
                    ?.CreateLogger("Fin.API.Security.RateLimiter");
                var remoteIp = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var userId = context.HttpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? context.HttpContext.User?.FindFirstValue("sub")
                             ?? "anonymous";

                logger?.LogWarning(
                    "Requisição bloqueada por Rate Limiting (429). Path: {RequestPath}, Method: {HttpMethod}, UserId: {UserId}, RemoteIp: {RemoteIp}",
                    context.HttpContext.Request.Path.Value,
                    context.HttpContext.Request.Method,
                    userId,
                    remoteIp);

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    errors = new[] { "Muitas requisições. Tente novamente em alguns instantes." }
                }, cancellationToken);
            };

            if (!rl.Enabled)
                return;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var path = httpContext.Request.Path.Value ?? string.Empty;
                if (IsHealthPath(path))
                    return RateLimitPartition.GetNoLimiter("health");

                var partitionKey = ResolvePartitionKey(httpContext);
                return RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: partitionKey,
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, rl.GlobalPermitLimit),
                        Window = TimeSpan.FromSeconds(Math.Max(1, rl.GlobalWindowSeconds)),
                        SegmentsPerWindow = 4,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });
        });

        return builder;
    }

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
            headers.Remove("X-Powered-By");

            if (!path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase))
            {
                headers["Content-Security-Policy"] =
                    "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none';";
            }

            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                headers["Pragma"] = "no-cache";
            }

            await next();
        });

        return app;
    }

    private static string ResolvePartitionKey(HttpContext context)
    {
        var userId = context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? context.User?.FindFirstValue("sub");

        if (!string.IsNullOrWhiteSpace(userId))
            return $"user:{userId}";

        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return $"ip:{clientIp}";
    }

    private static bool IsHealthPath(string path) =>
        path.EndsWith("/health", StringComparison.OrdinalIgnoreCase);
}
