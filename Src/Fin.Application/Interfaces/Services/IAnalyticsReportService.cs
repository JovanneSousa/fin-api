using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IAnalyticsReportService
{
    Task<FinancialHealthResponse?> GetFinancialHealthAsync(string userId, string? competence = null, CancellationToken ct = default);
    Task<CalendarReportResponse?> GetCalendarAsync(string userId, int year, int month, string? walletId = null, string? creditCardId = null, CancellationToken ct = default);
    Task<ComparativeReportResponse?> GetComparativeAsync(string userId, ComparativeReportFilter filter, CancellationToken ct = default);
}
