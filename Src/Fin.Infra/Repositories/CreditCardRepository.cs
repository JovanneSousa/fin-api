using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class CreditCardRepository : BaseRepository, ICreditCardRepository
{
    public CreditCardRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<CreditCard>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.CreditCards
                .AsNoTracking()
                .Include(c => c.Cor)
                .Include(c => c.DefaultWallet)
                .Where(c => c.UserId == userId && c.IsActive)
                .OrderBy(c => c.Name)
                .ToListAsync(ct));

    public async Task<IReadOnlyList<CreditCard>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.CreditCards
                .AsNoTracking()
                .Include(c => c.Cor)
                .Include(c => c.DefaultWallet)
                .Where(c => c.UserId == userId && c.IsActive &&
                            (c.NormalizedName.Contains(normalizedQuery) ||
                             (c.NormalizedNickname != null && c.NormalizedNickname.Contains(normalizedQuery))))
                .OrderBy(c => c.Name)
                .ToListAsync(ct));

    public async Task<CreditCard?> GetByIdAsync(string id, string userId, bool asNoTracking = false, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<CreditCard> query = _context.CreditCards
                .Include(c => c.Cor)
                .Include(c => c.DefaultWallet);
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        });

    public async Task<decimal> GetCommittedLimitAsync(string creditCardId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var unpaidInvoices = await _context.Invoices
                .AsNoTracking()
                .Where(i => i.CreditCardId == creditCardId && i.Status != InvoiceStatus.Paid)
                .Select(i => new { i.TotalAmount, i.CarriedOverAmount, i.PaidAmount })
                .ToListAsync(ct);

            return unpaidInvoices.Sum(i => Math.Max(0m, i.TotalAmount + i.CarriedOverAmount - i.PaidAmount));
        });

    public async Task<bool> AddAsync(CreditCard card, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.CreditCards.Add(card);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdateAsync(CreditCard card, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.CreditCards.Update(card);
            await _context.SaveChangesAsync(ct);
            return true;
        });
}
