using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Fin.API.Configuration;

public static class AuthConfig
{
    public static IServiceCollection AddOidcAuthConfig(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var authority = configuration["Auth:Authority"]?.Trim();
        if (string.IsNullOrWhiteSpace(authority))
        {
            throw new InvalidOperationException(
                "Configuração obrigatória 'Auth:Authority' não encontrada. Informe a URL base da Identix (ex.: https://auth.seudominio.com).");
        }

        var audience = configuration["Auth:Audience"]?.Trim();
        if (string.IsNullOrWhiteSpace(audience))
            audience = "FIN";

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = !environment.IsDevelopment();
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidTypes = new[] { "at+jwt" },
                    ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.ContentType = "application/json";

                        var payload = JsonSerializer.Serialize(new
                        {
                            success = false,
                            errors = new[] { "Token de autenticação ausente, inválido ou expirado." }
                        });

                        await context.Response.WriteAsync(payload);
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        context.Response.ContentType = "application/json";

                        var payload = JsonSerializer.Serialize(new
                        {
                            success = false,
                            errors = new[] { "Usuário autenticado não possui permissão para acessar este recurso." }
                        });

                        await context.Response.WriteAsync(payload);
                    }
                };
            });

        services.AddAuthorization();

        return services;
    }
}
