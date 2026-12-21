using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IInstallmentPlanRepository
{
    Task<IReadOnlyList<InstallmentPlan>> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<InstallmentPlan?> GetByIdAsync(string id, string userId, bool includeTransactions = true, CancellationToken ct = default);
    Task<bool> AddAsync(InstallmentPlan plan, CancellationToken ct = default);
    Task<bool> UpdateAsync(InstallmentPlan plan, CancellationToken ct = default);
    Task<bool> DeleteAsync(InstallmentPlan plan, CancellationToken ct = default);
}
