using Fin.API.Extensions;
using Fin.API.Middlewares;

namespace Fin.Api.Configuration
{
    public static class CorsConfig
    {
        public static IServiceCollection AddCorsConfig(this IServiceCollection services, IConfiguration configuration)
        {
            var allowedOrigin = configuration
                .GetSection("MEU_APP")
                .GetChildren()
                .Select(x => x.Value)
                .ToArray();

            if (allowedOrigin == null || allowedOrigin.Length == 0)
                throw new InvalidOperationException("Nenhuma origem configurada em 'MEU_APP'");

            services.AddCors(o =>
            {
                o.AddPolicy("Production", policy =>
                {
                    policy
                        .WithOrigins(allowedOrigin)
                        .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                        .WithHeaders("Authorization", "Content-Type", "Accept", "Idempotency-Key", CorrelationIdMiddleware.CorrelationHeader)
                        .AllowCredentials()
                        .WithExposedHeaders(
                            CorrelationIdMiddleware.CorrelationHeader,
                            DeprecatedEndpointAttribute.DeprecationHeader,
                            DeprecatedEndpointAttribute.LinkHeader);
                });
            });

            return services;
        }
    }
}
