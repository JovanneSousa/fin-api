using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IMonthlySnapshotRepository
{
    Task<IReadOnlyList<MonthlySnapshot>> GetRangeAsync(string userId, string fromCompetence, string toCompetence, CancellationToken ct = default);
    Task<MonthlySnapshot?> GetByCompetenceAsync(string userId, string competence, bool asNoTracking = true, CancellationToken ct = default);
    Task<bool> UpsertAsync(MonthlySnapshot snapshot, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetActiveUserIdsAsync(CancellationToken ct = default);
}
