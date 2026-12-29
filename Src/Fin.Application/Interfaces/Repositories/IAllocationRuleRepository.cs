using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IAllocationRuleRepository
{
    Task<AllocationRule?> GetByUserIdAsync(string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<bool> AddAsync(AllocationRule rule, CancellationToken ct = default);
    Task<bool> UpdateAsync(AllocationRule rule, CancellationToken ct = default);
}
