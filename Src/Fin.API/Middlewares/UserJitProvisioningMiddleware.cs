using System.Security.Claims;
using Fin.Application.Interfaces.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Fin.API.Middlewares;

public sealed class UserJitProvisioningMiddleware
{
    private static readonly TimeSpan CacheSlidingExpiration = TimeSpan.FromMinutes(30);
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

            if (!string.IsNullOrWhiteSpace(userId))
            {
                var name = context.User.FindFirstValue("name")
                           ?? context.User.FindFirstValue("preferred_username")
                           ?? userId;
                var email = context.User.FindFirstValue("email")
                            ?? context.User.FindFirstValue(ClaimTypes.Email)
                            ?? string.Empty;

                var cacheKey = $"jit-user:{userId}";
                var fingerprint = $"{name}|{email}";

                if (!_cache.TryGetValue<string>(cacheKey, out var cachedFingerprint) ||
                    !string.Equals(cachedFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    var synced = await usuarioService.GarantirUsuarioAsync(
                        userId,
                        name,
                        email,
                        context.RequestAborted);

                    if (synced)
                    {
                        _cache.Set(cacheKey, fingerprint, new MemoryCacheEntryOptions
                        {
                            SlidingExpiration = CacheSlidingExpiration
                        });
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Não foi possível concluir o JIT provisioning do usuário {UserId}.",
                            userId);
                    }
                }
            }
        }

        await _next(context);
    }
}
