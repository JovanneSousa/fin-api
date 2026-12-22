using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class InstallmentPlanRepository : BaseRepository, IInstallmentPlanRepository
{
    public InstallmentPlanRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<InstallmentPlan>> GetByUserIdAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.InstallmentPlans
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Category)
                .Include(p => p.CreditCard)
                .Include(p => p.Transactions)
                    .ThenInclude(t => t.Invoice)
                .Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync(ct));

    public async Task<InstallmentPlan?> GetByIdAsync(string id, string userId, bool includeTransactions = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<InstallmentPlan> query = _context.InstallmentPlans
                .Include(p => p.Category)
                .Include(p => p.CreditCard);
            if (includeTransactions)
                query = query.Include(p => p.Transactions).ThenInclude(t => t.Invoice);

            return await query.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct);
        });

    public async Task<bool> AddAsync(InstallmentPlan plan, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InstallmentPlans.Add(plan);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdateAsync(InstallmentPlan plan, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InstallmentPlans.Update(plan);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> DeleteAsync(InstallmentPlan plan, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InstallmentPlans.Remove(plan);
            await _context.SaveChangesAsync(ct);
            return true;
        });
}
