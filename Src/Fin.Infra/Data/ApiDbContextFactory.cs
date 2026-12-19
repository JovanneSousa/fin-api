using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Fin.Infra.Data
{
    public class ApiDbContextFactory : IDesignTimeDbContextFactory<ApiDbContext>
    {
        private const string UserSecretsId = "c0851c9e-7aa5-45de-86bb-f9d2876d85bf";

        public ApiDbContext CreateDbContext(string[] args)
        {
            var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var apiBasePath = ResolveApiBasePath();

            var configuration = new ConfigurationBuilder()
                .SetBasePath(apiBasePath)
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile($"appsettings.{environment}.json", optional: true)
                .AddUserSecrets(UserSecretsId)
                .AddEnvironmentVariables()
                .Build();

            var connectionString =
                configuration.GetConnectionString("DefaultConnection")
                ?? Environment.GetEnvironmentVariable("DEFAULT_CONNECTION");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string não configurada para design-time. " +
                    "Configure 'ConnectionStrings:DefaultConnection' via User Secrets ou a variável de ambiente 'DEFAULT_CONNECTION'.");
            }

            var optionsBuilder = new DbContextOptionsBuilder<ApiDbContext>();
            optionsBuilder.UseNpgsql(connectionString);

            return new ApiDbContext(optionsBuilder.Options);
        }

        private static string ResolveApiBasePath()
        {
            var currentDir = Directory.GetCurrentDirectory();
            var candidateFromRoot = Path.Combine(currentDir, "Src", "Fin.API");
            if (Directory.Exists(candidateFromRoot))
                return candidateFromRoot;

            var candidateFromInfra = Path.GetFullPath(Path.Combine(currentDir, "..", "Fin.API"));
            if (Directory.Exists(candidateFromInfra))
                return candidateFromInfra;

            return currentDir;
        }
    }
}
