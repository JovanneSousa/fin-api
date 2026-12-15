using Serilog;
using Serilog.Events;
using Serilog.Sinks.Grafana.Loki;

namespace Fin.Api.Configuration
{
    public static class SerilogConfig
    {
        public static IServiceCollection AddSerilogConfig(
            this IServiceCollection services,
            IHostBuilder host,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            var loggerConfiguration = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .Enrich.WithEnvironmentName()
                .Enrich.WithThreadId()
                .Enrich.WithProperty("Application", "fin-api")
                .WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{TraceId}] {Message:lj}{NewLine}{Exception}");

            var lokiUrl = configuration["Loki:Url"];

            if (!environment.IsDevelopment() && string.IsNullOrWhiteSpace(lokiUrl))
                throw new InvalidOperationException("Configuração 'Loki:Url' não informada para o ambiente atual.");

            if (!string.IsNullOrWhiteSpace(lokiUrl))
            {
                var lokiUsername = configuration["Loki:Username"];
                var lokiPassword = configuration["Loki:Password"];

                LokiCredentials credentials = !string.IsNullOrWhiteSpace(lokiUsername)
                    ? new LokiCredentials { Login = lokiUsername, Password = lokiPassword }
                    : null;

                loggerConfiguration.WriteTo.GrafanaLoki(
                    uri: lokiUrl,
                    labels: new[]
                    {
                        new LokiLabel { Key = "app", Value = "fin-api" },
                        new LokiLabel { Key = "env", Value = ResolveLokiEnv(configuration, environment) }
                    },
                    propertiesAsLabels: new[] { "level" },
                    credentials: credentials);
            }

            Log.Logger = loggerConfiguration.CreateLogger();

            host.UseSerilog();

            return services;
        }

        private static string ResolveLokiEnv(IConfiguration configuration, IHostEnvironment environment)
        {
            var configuredEnv = configuration["Loki:Env"];
            if (!string.IsNullOrWhiteSpace(configuredEnv))
                return configuredEnv.Trim().ToLowerInvariant();

            return environment.EnvironmentName.Trim().ToLowerInvariant() switch
            {
                "production" or "prod" or "prd" => "prd",
                "staging" or "homolog" or "homologation" or "hml" or "preview" => "hml",
                "development" or "dev" => "dev",
                var other => other
            };
        }
    }
}
