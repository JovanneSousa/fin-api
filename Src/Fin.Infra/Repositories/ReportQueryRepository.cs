using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class ReportQueryRepository : BaseRepository, IReportQueryRepository
{
    public ReportQueryRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<ReportWalletSnapshotRow>> GetWalletsCashAsOfAsync(
        string userId,
        DateTime exclusiveEndUtc,
        string? walletId = null,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var walletsQuery = _context.Wallets
                .AsNoTracking()
                .Where(w => w.UserId == userId && w.IsActive);

            if (!string.IsNullOrWhiteSpace(walletId))
                walletsQuery = walletsQuery.Where(w => w.Id == walletId);

            var wallets = await walletsQuery
                .OrderByDescending(w => w.IsDefault)
                .ThenBy(w => w.Name)
                .Select(w => new { w.Id, w.Name, w.Nickname, w.Type, w.InitialBalance })
                .ToListAsync(ct);

            if (wallets.Count == 0)
                return (IReadOnlyList<ReportWalletSnapshotRow>)Array.Empty<ReportWalletSnapshotRow>();

            var walletIds = wallets.Select(w => w.Id).ToHashSet();

            var reserves = await _context.WalletReserves
                .AsNoTracking()
                .Where(r => r.UserId == userId && r.IsActive && walletIds.Contains(r.WalletId))
                .Select(r => new { r.WalletId, r.CurrentAmount })
                .ToListAsync(ct);

            var reservedByWallet = reserves
                .GroupBy(r => r.WalletId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.CurrentAmount));

            var settledTxs = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.WalletId != null
                            && walletIds.Contains(t.WalletId)
                            && t.InvoiceId == null
                            && t.Status == TransactionStatus.Settled
                            && t.DataMovimentacao < exclusiveEndUtc)
                .Select(t => new { t.WalletId, t.Type, t.Nature, t.Valor })
                .ToListAsync(ct);

            var deltaByWallet = settledTxs
                .GroupBy(t => t.WalletId!)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(t => IsCashInflow(t.Type, t.Nature) ? t.Valor : -t.Valor));

            return wallets.Select(w => new ReportWalletSnapshotRow(
                w.Id,
                w.Name,
                w.Nickname,
                w.Type,
                w.InitialBalance,
                reservedByWallet.TryGetValue(w.Id, out var res) ? res : 0m,
                deltaByWallet.TryGetValue(w.Id, out var delta) ? delta : 0m
            )).ToList();
        });

    public async Task<decimal> GetTotalUnpaidCreditCardPassivesAsync(
        string userId,
        DateTime? asOfUtc = null,
        string? walletId = null,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            if (asOfUtc.HasValue)
            {
                // Cálculo histórico para snapshots passados: soma compras/estornos em faturas até asOfUtc
                // menos liquidações de fatura pagas até asOfUtc
                var cardTxQuery = _context.Transactions
                    .AsNoTracking()
                    .Where(t => t.UserId == userId
                                && t.InvoiceId != null
                                && t.Status != TransactionStatus.Cancelled
                                && t.DataMovimentacao < asOfUtc.Value);

                if (!string.IsNullOrWhiteSpace(walletId))
                    cardTxQuery = cardTxQuery.Where(t => t.Invoice != null && t.Invoice.CreditCard != null && t.Invoice.CreditCard.DefaultWalletId == walletId);

                var cardRows = await cardTxQuery
                    .Select(t => new { t.Nature, t.Valor })
                    .ToListAsync(ct);

                var totalCharged = cardRows.Sum(r => r.Nature == TransactionNature.Refund ? -r.Valor : r.Valor);

                var paymentsQuery = _context.InvoicePayments
                    .AsNoTracking()
                    .Where(p => p.Invoice != null
                                && p.Invoice.UserId == userId
                                && p.PaidAt < asOfUtc.Value);

                if (!string.IsNullOrWhiteSpace(walletId))
                    paymentsQuery = paymentsQuery.Where(p => p.WalletId == walletId);

                var paidAmounts = await paymentsQuery.Select(p => p.Amount).ToListAsync(ct);
                var totalPaid = paidAmounts.Sum();

                return Math.Max(0m, decimal.Round(totalCharged - totalPaid, 2, MidpointRounding.AwayFromZero));
            }

            // Estado atual em tempo real: soma saldo restante de todas as faturas não quitadas
            var invoicesQuery = _context.Invoices
                .AsNoTracking()
                .Where(i => i.UserId == userId
                            && i.Status != InvoiceStatus.Paid);

            if (!string.IsNullOrWhiteSpace(walletId))
                invoicesQuery = invoicesQuery.Where(i => i.CreditCard != null && i.CreditCard.DefaultWalletId == walletId);

            var invoices = await invoicesQuery
                .Select(i => new { i.TotalAmount, i.CarriedOverAmount, i.PaidAmount })
                .ToListAsync(ct);

            var remaining = invoices.Sum(i => Math.Max(0m, i.TotalAmount + i.CarriedOverAmount - i.PaidAmount));
            return decimal.Round(remaining, 2, MidpointRounding.AwayFromZero);
        });

    public async Task<IReadOnlyList<ReportInvoiceRow>> GetUnpaidInvoicesAsync(
        string userId,
        DateTime? fromDueDateUtc = null,
        DateTime? toDueDateExclusiveUtc = null,
        string? walletId = null,
        string? creditCardId = null,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.Invoices
                .AsNoTracking()
                .Where(i => i.UserId == userId && i.Status != InvoiceStatus.Paid);

            if (fromDueDateUtc.HasValue)
                query = query.Where(i => i.DueDate >= fromDueDateUtc.Value);
            if (toDueDateExclusiveUtc.HasValue)
                query = query.Where(i => i.DueDate < toDueDateExclusiveUtc.Value);
            if (!string.IsNullOrWhiteSpace(walletId))
                query = query.Where(i => i.CreditCard != null && i.CreditCard.DefaultWalletId == walletId);
            if (!string.IsNullOrWhiteSpace(creditCardId))
                query = query.Where(i => i.CreditCardId == creditCardId);

            var rows = await query
                .OrderBy(i => i.DueDate)
                .Select(i => new ReportInvoiceRow(
                    i.Id,
                    i.CreditCardId,
                    i.CreditCard != null ? (i.CreditCard.Nickname ?? i.CreditCard.Name) : "Cartão",
                    i.CreditCard != null ? i.CreditCard.DefaultWalletId : null,
                    i.Competence,
                    i.ClosingDate,
                    i.DueDate,
                    i.Status,
                    i.TotalAmount,
                    i.CarriedOverAmount,
                    i.PaidAmount))
                .ToListAsync(ct);

            return rows.Where(r => (r.TotalAmount + r.CarriedOverAmount - r.PaidAmount) > 0m).ToList();
        });

    public async Task<IReadOnlyList<ReportTransactionRow>> GetTransactionsInPeriodAsync(
        string userId,
        DateTime startUtc,
        DateTime endExclusiveUtc,
        AccountingRegime regime = AccountingRegime.Accrual,
        string? walletId = null,
        string? creditCardId = null,
        string? categoryId = null,
        bool includePendingOnly = false,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.DataMovimentacao >= startUtc
                            && t.DataMovimentacao < endExclusiveUtc
                            && t.Status != TransactionStatus.Cancelled
                            && t.Nature != TransactionNature.Transfer
                            && t.Nature != TransactionNature.BalanceAdjustment);

            if (includePendingOnly)
            {
                query = query.Where(t => t.Status == TransactionStatus.Pending && t.InvoiceId == null);
            }
            else if (regime == AccountingRegime.Accrual)
            {
                query = query.Where(t => t.Nature != TransactionNature.InvoiceSettlement);
            }
            else
            {
                query = query.Where(t => t.InvoiceId == null);
            }

            if (!string.IsNullOrWhiteSpace(walletId))
                query = query.Where(t => t.WalletId == walletId);
            if (!string.IsNullOrWhiteSpace(creditCardId))
                query = query.Where(t => t.Invoice != null && t.Invoice.CreditCardId == creditCardId);
            if (!string.IsNullOrWhiteSpace(categoryId))
                query = query.Where(t => t.CategoriaId == categoryId);

            return await query
                .OrderBy(t => t.DataMovimentacao)
                .Select(t => new ReportTransactionRow(
                    t.Id,
                    t.Titulo,
                    t.Valor,
                    t.Type,
                    t.Nature,
                    t.Status,
                    t.DataMovimentacao,
                    t.Competence,
                    t.CategoriaId,
                    t.Categoria != null ? t.Categoria.Name : null,
                    t.WalletId,
                    t.Wallet != null ? (t.Wallet.Nickname ?? t.Wallet.Name) : null,
                    t.InvoiceId,
                    t.Invoice != null ? t.Invoice.CreditCardId : null,
                    t.Invoice != null && t.Invoice.CreditCard != null
                        ? (t.Invoice.CreditCard.Nickname ?? t.Invoice.CreditCard.Name)
                        : null,
                    t.RecurrenceRuleId,
                    t.InstallmentPlanId))
                .ToListAsync(ct);
        });

    public async Task<IReadOnlyList<RecurrenceRule>> GetActiveRecurrenceRulesAsync(
        string userId,
        string? walletId = null,
        string? creditCardId = null,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.RecurrenceRules
                .AsNoTracking()
                .Include(r => r.Category)
                .Include(r => r.Wallet)
                .Include(r => r.CreditCard)
                .Where(r => r.UserId == userId && r.Status == RecurrenceStatus.Active);

            if (!string.IsNullOrWhiteSpace(walletId))
                query = query.Where(r => r.WalletId == walletId || (r.CreditCard != null && r.CreditCard.DefaultWalletId == walletId));
            if (!string.IsNullOrWhiteSpace(creditCardId))
                query = query.Where(r => r.CreditCardId == creditCardId);

            return await query.ToListAsync(ct);
        });

    public async Task<HashSet<(string RecurrenceRuleId, string Competence)>> GetMaterializedRecurrenceKeysAsync(
        string userId,
        IReadOnlyCollection<string> competences,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            if (competences.Count == 0)
                return new HashSet<(string, string)>();

            var rows = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.RecurrenceRuleId != null
                            && t.Status != TransactionStatus.Cancelled
                            && competences.Contains(t.Competence))
                .Select(t => new { t.RecurrenceRuleId, t.Competence })
                .ToListAsync(ct);

            return rows
                .Where(r => r.RecurrenceRuleId is not null)
                .Select(r => (r.RecurrenceRuleId!, r.Competence))
                .ToHashSet();
        });

    public async Task<decimal> GetNetSavingsTransfersInPeriodAsync(
        string userId,
        DateTime startUtc,
        DateTime endExclusiveUtc,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var transfers = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.Nature == TransactionNature.Transfer
                            && t.Status != TransactionStatus.Cancelled
                            && t.WalletId != null
                            && t.DataMovimentacao >= startUtc
                            && t.DataMovimentacao < endExclusiveUtc)
                .Select(t => new
                {
                    t.Id,
                    t.Type,
                    t.Valor,
                    t.RelatedTransactionId,
                    WalletType = t.Wallet != null ? t.Wallet.Type : WalletType.Checking
                })
                .ToListAsync(ct);

            if (transfers.Count == 0)
                return 0m;

            var byId = transfers.ToDictionary(t => t.Id);
            decimal net = 0m;

            foreach (var debit in transfers.Where(t => t.Type == TransacaoType.Despesa))
            {
                if (string.IsNullOrWhiteSpace(debit.RelatedTransactionId)
                    || !byId.TryGetValue(debit.RelatedTransactionId, out var credit))
                {
                    continue;
                }

                var sourceIsSavings = debit.WalletType is WalletType.Savings or WalletType.Investment;
                var destIsSavings = credit.WalletType is WalletType.Savings or WalletType.Investment;

                if (!sourceIsSavings && destIsSavings)
                    net += debit.Valor;
                else if (sourceIsSavings && !destIsSavings)
                    net -= debit.Valor;
            }

            return decimal.Round(net, 2, MidpointRounding.AwayFromZero);
        });

    public async Task<decimal> GetNetNonSavingsReserveMovementsInCompetenceAsync(
        string userId,
        string competence,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var rows = await _context.WalletReserveMovements
                .AsNoTracking()
                .Where(m => m.UserId == userId
                            && m.Competence == competence
                            && m.Wallet != null
                            && m.Wallet.Type != WalletType.Savings
                            && m.Wallet.Type != WalletType.Investment)
                .Select(m => new { m.Type, m.Amount })
                .ToListAsync(ct);

            var net = rows.Sum(r => r.Type == ReserveMovementType.Allocate ? r.Amount : -r.Amount);
            return decimal.Round(net, 2, MidpointRounding.AwayFromZero);
        });

    private static bool IsCashInflow(TransacaoType type, TransactionNature nature)
        => nature == TransactionNature.Income
           || nature == TransactionNature.Refund
           || (nature == TransactionNature.Transfer && type == TransacaoType.Renda)
           || (nature == TransactionNature.BalanceAdjustment && type == TransacaoType.Renda)
           || type == TransacaoType.Renda;
}
