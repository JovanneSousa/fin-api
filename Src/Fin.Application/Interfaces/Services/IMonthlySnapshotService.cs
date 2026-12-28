using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IMonthlySnapshotService
{
    Task<IReadOnlyList<MonthlySnapshotDto>> EnsureHistoryAndGetAsync(string userId, int months = 12, CancellationToken ct = default);
    Task<MonthlySnapshotDto?> RecalculateMonthAsync(string userId, string? competence = null, CancellationToken ct = default);
    Task<int> ConsolidateAllUsersAsync(DateTime referenceUtc, CancellationToken ct = default);
}
