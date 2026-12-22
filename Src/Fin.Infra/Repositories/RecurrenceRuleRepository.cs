using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class RecurrenceRuleRepository : BaseRepository, IRecurrenceRuleRepository
{
    public RecurrenceRuleRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<RecurrenceRule>> GetByUserIdAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.RecurrenceRules
                .AsNoTracking()
                .AsSplitQuery()
                .Include(r => r.Category)
                .Include(r => r.CreditCard)
                .Include(r => r.Wallet)
                .Include(r => r.AmountHistory.OrderByDescending(h => h.ChangedAt))
                .Where(r => r.UserId == userId)
                .OrderBy(r => r.Status)
                .ThenBy(r => r.Title)
                .ToListAsync(ct));

    public async Task<IReadOnlyList<RecurrenceRule>> GetAllActiveAsync(CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.RecurrenceRules
                .Where(r => r.Status == RecurrenceStatus.Active)
                .ToListAsync(ct));

    public async Task<RecurrenceRule?> GetByIdAsync(string id, string userId, bool includeHistory = false, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<RecurrenceRule> query = _context.RecurrenceRules.Include(r => r.Category);
            if (includeHistory)
                query = query.Include(r => r.AmountHistory.OrderByDescending(h => h.ChangedAt));

            return await query.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct);
        });

    public async Task<bool> ExistsCycleTransactionAsync(string recurrenceRuleId, string competence, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Transactions
                .AsNoTracking()
                .AnyAsync(t => t.RecurrenceRuleId == recurrenceRuleId && t.Competence == competence, ct));

    public async Task<bool> AddAsync(RecurrenceRule rule, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.RecurrenceRules.Add(rule);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdateAsync(RecurrenceRule rule, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.RecurrenceRules.Update(rule);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> AddAmountHistoryAsync(RecurrenceAmountHistory history, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.RecurrenceAmountHistories.Add(history);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> DeleteAsync(RecurrenceRule rule, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.RecurrenceRules.Remove(rule);
            await _context.SaveChangesAsync(ct);
            return true;
        });
}
