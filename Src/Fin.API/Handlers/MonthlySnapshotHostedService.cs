using Fin.Application.Interfaces.Services;

namespace Fin.API.Handlers;

public sealed class MonthlySnapshotHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MonthlySnapshotHostedService> _logger;

    public MonthlySnapshotHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<MonthlySnapshotHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var snapshotService = scope.ServiceProvider.GetRequiredService<IMonthlySnapshotService>();
                var count = await snapshotService.ConsolidateAllUsersAsync(DateTime.UtcNow, stoppingToken);

                if (count > 0)
                    _logger.LogInformation("MonthlySnapshotHostedService consolidou {Count} snapshots mensais.", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar consolidação periódica de MonthlySnapshots.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
