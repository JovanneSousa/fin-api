using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.ValueObjects;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class InvoiceRepository : BaseRepository, IInvoiceRepository
{
    public InvoiceRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<Invoice> GetOrCreateForCycleAsync(CreditCard card, BillingCycle cycle, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var existing = await _context.Invoices
                .FirstOrDefaultAsync(i => i.CreditCardId == card.Id && i.Competence == cycle.Competence, ct);

            if (existing is not null)
                return existing;

            var now = DateTime.UtcNow;
            var invoice = new Invoice
            {
                CreditCardId = card.Id,
                UserId = card.UserId,
                Competence = cycle.Competence,
                ClosingDate = cycle.ClosingDate,
                DueDate = cycle.DueDate,
                Status = InvoiceStatus.Open,
                TotalAmount = 0m,
                PaidAmount = 0m,
                CarriedOverAmount = 0m,
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Invoices.Add(invoice);
            await _context.SaveChangesAsync(ct);
            return invoice;
        });

    public async Task<Invoice?> GetByIdAsync(string id, string userId, bool includeDetails = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<Invoice> query = _context.Invoices.Include(i => i.CreditCard);
            if (includeDetails)
            {
                query = query
                    .AsSplitQuery()
                    .Include(i => i.Transactions.OrderByDescending(t => t.DataMovimentacao))
                        .ThenInclude(t => t.Categoria)
                    .Include(i => i.Payments.OrderByDescending(p => p.PaidAt));
            }

            return await query.FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId, ct);
        });

    public async Task<Invoice?> GetByCardAndCompetenceAsync(string creditCardId, string userId, string competence, bool includeDetails = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<Invoice> query = _context.Invoices.Include(i => i.CreditCard);
            if (includeDetails)
            {
                query = query
                    .AsSplitQuery()
                    .Include(i => i.Transactions.OrderByDescending(t => t.DataMovimentacao))
                        .ThenInclude(t => t.Categoria)
                    .Include(i => i.Payments.OrderByDescending(p => p.PaidAt));
            }

            return await query.FirstOrDefaultAsync(
                i => i.CreditCardId == creditCardId && i.UserId == userId && i.Competence == competence, ct);
        });

    public async Task<IReadOnlyList<Invoice>> GetTimelineByCardAsync(string creditCardId, string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Invoices
                .AsNoTracking()
                .Where(i => i.CreditCardId == creditCardId && i.UserId == userId)
                .OrderBy(i => i.Competence)
                .ToListAsync(ct));

    public async Task<IReadOnlyList<Transacao>> GetTransactionsByIdsAsync(string userId, IEnumerable<string> transactionIds, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var ids = transactionIds.Distinct().ToList();
            if (ids.Count == 0)
                return (IReadOnlyList<Transacao>)Array.Empty<Transacao>();

            return await _context.Transactions
                .Where(t => t.UserId == userId && ids.Contains(t.Id))
                .ToListAsync(ct);
        });

    public async Task<IReadOnlyList<Transacao>> GetTransactionsByInvoiceIdAsync(string invoiceId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Transactions
                .AsNoTracking()
                .Where(t => t.InvoiceId == invoiceId)
                .ToListAsync(ct));

    public async Task<bool> AddPaymentAsync(InvoicePayment payment, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InvoicePayments.Add(payment);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdatePaymentAsync(InvoicePayment payment, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InvoicePayments.Update(payment);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> RemovePaymentAsync(InvoicePayment payment, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.InvoicePayments.Remove(payment);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdateAsync(Invoice invoice, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Invoices.Update(invoice);
            await _context.SaveChangesAsync(ct);
            return true;
        });
}
