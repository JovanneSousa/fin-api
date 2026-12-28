using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IPatrimonyReportService
{
    Task<NetWorthResponse> GetNetWorthAsync(string userId, int months = 12, CancellationToken ct = default);
    Task<CashFlowForecastResponse> GetCashFlowForecastAsync(string userId, int months = 6, string? walletId = null, CancellationToken ct = default);
}
