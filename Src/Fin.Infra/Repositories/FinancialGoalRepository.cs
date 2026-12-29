using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class FinancialGoalRepository : BaseRepository, IFinancialGoalRepository
{
    public FinancialGoalRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<FinancialGoal>> GetByUserIdAsync(
        string userId,
        GoalStatus? status = null,
        GoalLinkType? linkType = null,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = BuildBaseQuery(userId, asNoTracking: true, includeDetails: true);

            if (status.HasValue)
                query = query.Where(g => g.Status == status.Value);

            if (linkType.HasValue)
                query = query.Where(g => g.LinkType == linkType.Value);

            return await query
                .OrderBy(g => g.Status)
                .ThenBy(g => g.TargetDate ?? DateTime.MaxValue)
                .ThenBy(g => g.Name)
                .ToListAsync(ct);
        });

    public async Task<FinancialGoal?> GetByIdAsync(
        string id,
        string userId,
        bool asNoTracking = true,
        bool includeContributions = false,
        bool includeDetails = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = BuildBaseQuery(userId, asNoTracking, includeDetails)
                .Where(g => g.Id == id);

            if (includeContributions)
                query = query.Include(g => g.Contributions.OrderByDescending(c => c.Date).ThenByDescending(c => c.CreatedAt));

            return await query.FirstOrDefaultAsync(ct);
        });

    public async Task<IReadOnlyList<FinancialGoal>> SearchByNameOrNicknameAsync(
        string userId,
        string normalizedQuery,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(normalizedQuery))
                return (IReadOnlyList<FinancialGoal>)Array.Empty<FinancialGoal>();

            return await BuildBaseQuery(userId, asNoTracking: true, includeDetails: true)
                .Where(g => g.Status != GoalStatus.Archived
                            && (g.NormalizedName.Contains(normalizedQuery)
                                || (g.NormalizedNickname != null && g.NormalizedNickname.Contains(normalizedQuery))))
                .OrderByDescending(g => g.NormalizedName == normalizedQuery || g.NormalizedNickname == normalizedQuery)
                .ThenBy(g => g.Name)
                .Take(10)
                .ToListAsync(ct);
        });

    private IQueryable<FinancialGoal> BuildBaseQuery(string userId, bool asNoTracking, bool includeDetails)
    {
        IQueryable<FinancialGoal> query = _context.FinancialGoals
            .Where(g => g.UserId == userId);

        if (asNoTracking)
            query = query.AsNoTracking();

        if (!includeDetails)
            return query;

        return query
            .AsSplitQuery()
            .Include(g => g.Wallet)
            .Include(g => g.WalletReserve)
                .ThenInclude(r => r!.Wallet)
            .Include(g => g.Cor)
            .Include(g => g.Icon);
    }

    public async Task<bool> AddAsync(FinancialGoal goal, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            await _context.FinancialGoals.AddAsync(goal, ct);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateAsync(FinancialGoal goal, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.FinancialGoals.Update(goal);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> DeleteAsync(FinancialGoal goal, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.FinancialGoals.Remove(goal);
            await SaveChangesAsync();
            return true;
        });

    public async Task<GoalContribution?> GetContributionByIdAsync(
        string contributionId,
        string goalId,
        string userId,
        bool asNoTracking = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<GoalContribution> query = _context.GoalContributions;
            if (asNoTracking)
                query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(
                c => c.Id == contributionId && c.GoalId == goalId && c.UserId == userId,
                ct);
        });

    public async Task<bool> AddContributionAsync(GoalContribution contribution, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            await _context.GoalContributions.AddAsync(contribution, ct);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> DeleteContributionAsync(GoalContribution contribution, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.GoalContributions.Remove(contribution);
            await SaveChangesAsync();
            return true;
        });
}
