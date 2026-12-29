using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class AllocationRuleRepository : BaseRepository, IAllocationRuleRepository
{
    public AllocationRuleRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<AllocationRule?> GetByUserIdAsync(
        string userId,
        bool asNoTracking = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<AllocationRule> query = _context.AllocationRules;
            if (asNoTracking)
                query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(r => r.UserId == userId, ct);
        });

    public async Task<bool> AddAsync(AllocationRule rule, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            await _context.AllocationRules.AddAsync(rule, ct);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateAsync(AllocationRule rule, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.AllocationRules.Update(rule);
            await SaveChangesAsync();
            return true;
        });
}
