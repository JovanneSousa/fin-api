using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IFinancialGoalRepository
{
    Task<IReadOnlyList<FinancialGoal>> GetByUserIdAsync(
        string userId,
        GoalStatus? status = null,
        GoalLinkType? linkType = null,
        CancellationToken ct = default);

    Task<FinancialGoal?> GetByIdAsync(
        string id,
        string userId,
        bool asNoTracking = true,
        bool includeContributions = false,
        bool includeDetails = true,
        CancellationToken ct = default);

    Task<IReadOnlyList<FinancialGoal>> SearchByNameOrNicknameAsync(
        string userId,
        string normalizedQuery,
        CancellationToken ct = default);

    Task<bool> AddAsync(FinancialGoal goal, CancellationToken ct = default);
    Task<bool> UpdateAsync(FinancialGoal goal, CancellationToken ct = default);
    Task<bool> DeleteAsync(FinancialGoal goal, CancellationToken ct = default);

    // GoalContributions
    Task<GoalContribution?> GetContributionByIdAsync(string contributionId, string goalId, string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<bool> AddContributionAsync(GoalContribution contribution, CancellationToken ct = default);
    Task<bool> DeleteContributionAsync(GoalContribution contribution, CancellationToken ct = default);
}
