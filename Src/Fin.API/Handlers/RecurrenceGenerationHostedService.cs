using Fin.Application.Interfaces.Services;

namespace Fin.API.Handlers;

public sealed class RecurrenceGenerationHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RecurrenceGenerationHostedService> _logger;

    public RecurrenceGenerationHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<RecurrenceGenerationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Delay inicial curto para não competir com o startup da API
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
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
                var recurrenceService = scope.ServiceProvider.GetRequiredService<IRecurrenceService>();
                var created = await recurrenceService.GenerateDueTransactionsAsync(DateTime.UtcNow, stoppingToken);

                if (created > 0)
                    _logger.LogInformation("RecurrenceGenerationHostedService gerou {Count} lançamentos de ciclo.", created);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar geração periódica de recorrências.");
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
