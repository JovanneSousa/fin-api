using System.Security.Claims;
using Fin.Application.Interfaces.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Fin.API.Middlewares;

public sealed class UserJitProvisioningMiddleware
{
    private static readonly TimeSpan CacheSlidingExpiration = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan CacheAbsoluteExpiration = TimeSpan.FromHours(6);
    private readonly RequestDelegate _next;
    private readonly IMemoryCache _cache;
    private readonly ILogger<UserJitProvisioningMiddleware> _logger;

    public UserJitProvisioningMiddleware(
        RequestDelegate next,
        IMemoryCache cache,
        ILogger<UserJitProvisioningMiddleware> logger)
    {
        _next = next;
        _cache = cache;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IUsuarioService usuarioService)
    {
        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue("sub")
                         ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

            var email = context.User.FindFirstValue("email")
                        ?? context.User.FindFirstValue(ClaimTypes.Email);
            var preferredUsername = context.User.FindFirstValue("preferred_username");

            // Ignora tokens M2M (client_credentials) que não possuem contexto de usuário final
            var hasUserContext = !string.IsNullOrWhiteSpace(email)
                                 || !string.IsNullOrWhiteSpace(preferredUsername);

            if (!string.IsNullOrWhiteSpace(userId) && hasUserContext)
            {
                var name = context.User.FindFirstValue("name")
                           ?? preferredUsername
                           ?? userId;
                var normalizedEmail = email ?? string.Empty;

                var cacheKey = $"jit-user:{userId}";
                var fingerprint = $"{name}|{normalizedEmail}";

                if (!_cache.TryGetValue<string>(cacheKey, out var cachedFingerprint) ||
                    !string.Equals(cachedFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    var synced = await usuarioService.GarantirUsuarioAsync(
                        userId,
                        name,
                        normalizedEmail,
                        context.RequestAborted);

                    if (synced)
                    {
                        _cache.Set(cacheKey, fingerprint, new MemoryCacheEntryOptions
                        {
                            SlidingExpiration = CacheSlidingExpiration,
                            AbsoluteExpirationRelativeToNow = CacheAbsoluteExpiration
                        });
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Não foi possível concluir o JIT provisioning do usuário {UserId}. Abortando requisição com 503.",
                            userId);

                        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                        context.Response.ContentType = "application/json";
                        await context.Response.WriteAsJsonAsync(new
                        {
                            success = false,
                            errors = new[] { "Não foi possível sincronizar o perfil do usuário no momento. Tente novamente." }
                        }, context.RequestAborted);
                        return;
                    }
                }
            }
        }

        await _next(context);
    }
}
