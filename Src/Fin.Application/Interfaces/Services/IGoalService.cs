using Fin.Application.DTOs;
using Fin.Domain.Enums;

namespace Fin.Application.Interfaces.Services;

public interface IGoalService
{
    Task<FinancialGoalsSummaryResponse?> ListGoalsAsync(
        string userId,
        GoalStatus? status = null,
        GoalLinkType? linkType = null,
        CancellationToken ct = default);

    Task<FinancialGoalResponse?> GetByIdAsync(string userId, string goalId, CancellationToken ct = default);

    Task<IReadOnlyList<FinancialGoalResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default);

    Task<FinancialGoalResponse?> CreateAsync(string userId, CreateFinancialGoalRequest request, CancellationToken ct = default);

    Task<FinancialGoalResponse?> UpdateAsync(string userId, string goalId, UpdateFinancialGoalRequest request, CancellationToken ct = default);

    Task<bool> DeleteAsync(string userId, string goalId, CancellationToken ct = default);

    Task<FinancialGoalResponse?> AddContributionAsync(string userId, string goalId, GoalContributionRequest request, CancellationToken ct = default);

    Task<FinancialGoalResponse?> WithdrawContributionAsync(string userId, string goalId, GoalContributionRequest request, CancellationToken ct = default);

    Task<FinancialGoalResponse?> DeleteContributionAsync(string userId, string goalId, string contributionId, CancellationToken ct = default);
}
