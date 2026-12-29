using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IAllocationRuleService
{
    Task<AllocationRuleResponse?> GetAllocationRuleAsync(string userId, CancellationToken ct = default);
    Task<AllocationRuleResponse?> UpsertAllocationRuleAsync(string userId, UpsertAllocationRuleRequest request, CancellationToken ct = default);
    Task<AllocationSummaryResponse?> GetAllocationSummaryAsync(string userId, string? competence = null, CancellationToken ct = default);
}
