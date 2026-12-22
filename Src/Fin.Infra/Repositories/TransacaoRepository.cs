using Fin.Application.DTOs;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;
using Fin.Domain.Enums;
using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Exceptions;

namespace Fin.Infra.Repositories
{
    public class TransacaoRepository : BaseRepository, ITransacaoRepository
    {
        public TransacaoRepository(ApiDbContext context) : base(context)
        {
        }

        public async Task<decimal> GetSaldoTotal(string userId, DateTime date)
        {
            var summary = await GetBalanceSummaryAsync(userId, date);
            return summary.RealBalance;
        }

        public async Task<BalanceSummaryResponse> GetBalanceSummaryAsync(string userId, DateTime date, string? walletId = null)
            => await ExecuteAsync(async () =>
            {
                var walletsQuery = _context.Wallets
                    .AsNoTracking()
                    .Where(w => w.UserId == userId && w.IsActive);

                if (!string.IsNullOrWhiteSpace(walletId))
                    walletsQuery = walletsQuery.Where(w => w.Id == walletId);

                var initialBalance = await walletsQuery.SumAsync(w => (decimal?)w.InitialBalance ?? 0m);

                var txQuery = _context.Transactions
                    .AsNoTracking()
                    .Where(t => t.UserId == userId
                                && t.DataMovimentacao < date
                                && t.InvoiceId == null
                                && t.Status != TransactionStatus.Cancelled
                                && t.Nature != TransactionNature.Transfer);

                if (!string.IsNullOrWhiteSpace(walletId))
                    txQuery = txQuery.Where(t => t.WalletId == walletId);

                var settledDelta = await txQuery
                    .Where(t => t.Status == TransactionStatus.Settled)
                    .SumAsync(t => (t.Nature == TransactionNature.Income || t.Nature == TransactionNature.Refund || t.Type == TransacaoType.Renda)
                        ? (decimal?)t.Valor ?? 0m
                        : -(decimal?)t.Valor ?? 0m);

                var pendingIncome = await txQuery
                    .Where(t => t.Status == TransactionStatus.Pending &&
                                (t.Nature == TransactionNature.Income || t.Nature == TransactionNature.Refund || t.Type == TransacaoType.Renda))
                    .SumAsync(t => (decimal?)t.Valor ?? 0m);

                var pendingExpense = await txQuery
                    .Where(t => t.Status == TransactionStatus.Pending &&
                                t.Nature != TransactionNature.Income &&
                                t.Nature != TransactionNature.Refund &&
                                t.Type == TransacaoType.Despesa)
                    .SumAsync(t => (decimal?)t.Valor ?? 0m);

                var realBalance = initialBalance + settledDelta;
                return new BalanceSummaryResponse
                {
                    RealBalance = realBalance,
                    PendingIncome = pendingIncome,
                    PendingExpense = pendingExpense,
                    ProjectedBalance = realBalance + pendingIncome - pendingExpense
                };
            });

        public async Task<List<SaldoMensalDTO>> GetValuesByMonth(
            string userId,
            DateTime dataInicial,
            DateTime dataFinal)
            => await ExecuteAsync(async () =>
            {
                var rows = await _context.Transactions
                    .AsNoTracking()
                    .Where(t => t.UserId == userId &&
                                t.DataMovimentacao >= dataInicial &&
                                t.DataMovimentacao <= dataFinal &&
                                t.Status != TransactionStatus.Cancelled &&
                                t.Nature != TransactionNature.Transfer &&
                                t.Nature != TransactionNature.InvoiceSettlement)
                    .Select(t => new
                    {
                        t.DataMovimentacao.Year,
                        t.DataMovimentacao.Month,
                        t.Type,
                        t.Nature,
                        t.Valor
                    })
                    .ToListAsync();

                return rows
                    .GroupBy(r => new { r.Year, r.Month })
                    .Select(g => new SaldoMensalDTO
                    {
                        Mes = new DateTime(g.Key.Year, g.Key.Month, 1),
                        Receita = g.Where(t => t.Type == TransacaoType.Renda && t.Nature != TransactionNature.Refund).Sum(t => t.Valor),
                        Despesa = g.Where(t => t.Type == TransacaoType.Despesa && t.Nature != TransactionNature.Refund).Sum(t => t.Valor)
                                  - g.Where(t => t.Nature == TransactionNature.Refund).Sum(t => t.Valor)
                    })
                    .OrderBy(x => x.Mes)
                    .ToList();
            });

        public async Task<Transacao?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey)
            => await ExecuteAsync(async () =>
                await _context.Transactions
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.IconePadrao)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.CorPadrao)
                    .Include(t => t.TransactionTags)
                        .ThenInclude(tt => tt.Tag)
                            .ThenInclude(tag => tag.Cor)
                    .Include(t => t.Invoice)
                        .ThenInclude(i => i.CreditCard)
                    .FirstOrDefaultAsync(t => t.UserId == userId && t.IdempotencyKey == idempotencyKey));

        public async Task<decimal> GetRefundedAmountAsync(string relatedTransactionId)
            => await ExecuteAsync(async () =>
                await _context.Transactions
                    .AsNoTracking()
                    .Where(t => t.RelatedTransactionId == relatedTransactionId
                                && t.Nature == TransactionNature.Refund
                                && t.Status != TransactionStatus.Cancelled)
                    .SumAsync(t => (decimal?)t.Valor ?? 0m));

        public async Task<bool> ReplaceTagsAsync(string transactionId, IEnumerable<string> tagIds)
            => await ExecuteAsync(async () =>
            {
                var existing = await _context.TransactionTags
                    .Where(tt => tt.TransactionId == transactionId)
                    .ToListAsync();

                if (existing.Count > 0)
                    _context.TransactionTags.RemoveRange(existing);

                var distinctIds = tagIds.Distinct().ToList();
                foreach (var tagId in distinctIds)
                {
                    _context.TransactionTags.Add(new TransactionTag
                    {
                        TransactionId = transactionId,
                        TagId = tagId
                    });
                }

                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> TransactionsExistsByCategoryAsync(string userId, string categoryId)
            => await ExecuteAsync(async () 
                => await _context.Transactions
                    .AnyAsync(t => t.UserId == userId && t.CategoriaId == categoryId));

        public async Task<Transacao> GetByIdAsync(string id, string userId, bool asNoTracking = false)
            => await ExecuteAsync(async () =>
            {
                IQueryable<Transacao> query = _context.Transactions;

                if (asNoTracking)
                    query = query.AsNoTracking();

                return await query
                    .AsSplitQuery()
                    .Include(t => t.Categoria)
                        .ThenInclude(t => t.IconePadrao)
                    .Include(t => t.Categoria)
                        .ThenInclude(t => t.CorPadrao)
                    .Include(t => t.Categoria)
                        .ThenInclude(t => t.IconeCategoriaUsuario
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Icone)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.CorCategoriaUsuarios
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Cor)
                    .Include(t => t.TransactionTags)
                        .ThenInclude(tt => tt.Tag)
                            .ThenInclude(tag => tag.Cor)
                    .Include(t => t.Invoice)
                        .ThenInclude(i => i.CreditCard)
                    .FirstOrDefaultAsync(t => t.Id == id);
            });

        public async Task<(IEnumerable<Transacao> Items, int TotalCount)> GetPagedAsync(string userId, int page, int pageSize)
            => await ExecuteAsync(async () =>
            {
                var baseQuery = _context.Transactions
                    .AsNoTracking()
                    .Where(t => t.UserId == userId);

                var totalCount = await baseQuery.CountAsync();

                if (totalCount == 0)
                    return ((IEnumerable<Transacao>)Array.Empty<Transacao>(), 0);

                var items = await baseQuery
                    .AsSplitQuery()
                    .OrderByDescending(t => t.DataMovimentacao)
                    .ThenByDescending(t => t.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.IconePadrao)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.IconeCategoriaUsuario
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Icone)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.CorPadrao)
                    .Include(t => t.Categoria)
                        .ThenInclude(c => c.CorCategoriaUsuarios
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Cor)
                    .Include(t => t.TransactionTags)
                        .ThenInclude(tt => tt.Tag)
                            .ThenInclude(tag => tag.Cor)
                    .Include(t => t.Invoice)
                        .ThenInclude(i => i.CreditCard)
                    .ToListAsync();

                return ((IEnumerable<Transacao>)items, totalCount);
            });

        public async Task<bool> AddAsync(Transacao transaction)
            => await ExecuteAsync(async () =>
            {
                _context.Transactions.Add(transaction);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> UpdateAsync(Transacao transaction)
            => await ExecuteAsync(
                async () =>
                {
                    _context.Transactions.Update(transaction);
                    await SaveChangesAsync();
                    return true;
                });

        public async Task<bool> DeleteAsync(Transacao transacao)
            => await ExecuteAsync(async () =>
            {
                _context.Transactions.Remove(transacao);
                await SaveChangesAsync();
                return true;
            });

        public async Task<IEnumerable<Transacao>> GetByPeriodAsync(string userId, DateTime startDate, DateTime endDate)
            => await ExecuteAsync(async () =>
            {
                 return await _context.Transactions
                    .Where(t => t.UserId == userId 
                                && t.DataMovimentacao >= startDate 
                                && t.DataMovimentacao <= endDate)
                        .AsNoTracking()
                        .AsSplitQuery()
                        .OrderByDescending(t => t.DataMovimentacao)
                        .ThenByDescending(t => t.CreatedAt)
                        .Include(t => t.Categoria)
                            .ThenInclude(c => c.IconePadrao)
                        .Include(t => t.Categoria)
                            .ThenInclude(c => c.IconeCategoriaUsuario
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Icone)
                        .Include(c => c.Categoria)
                            .ThenInclude(c => c.CorPadrao)
                        .Include(t => t.Categoria)
                            .ThenInclude(c => c.CorCategoriaUsuarios
                            .Where(c => c.UserId == userId))
                            .ThenInclude(c => c.Cor)
                        .Include(t => t.TransactionTags)
                            .ThenInclude(tt => tt.Tag)
                                .ThenInclude(tag => tag.Cor)
                        .Include(t => t.Invoice)
                            .ThenInclude(i => i.CreditCard)
                        .ToListAsync();
            });

        public async Task<bool> UpdateRangeAsync(List<Transacao> transactions)
            => await ExecuteAsync(async () =>
            {
                _context.UpdateRange(transactions);
                await SaveChangesAsync();
                return true;
            });

        public async Task<List<Transacao>> GetByParentTransactionId(string parentTrancationId)
            => await ExecuteAsync(
                async () => await _context.Transactions
                            .Where(t => t.ParentTransactionId == parentTrancationId)
                            .ToListAsync());

        public async Task<bool> RemoveRangeAsync(List<Transacao> transacao)
            => await ExecuteAsync(async () =>
            {
                _context.Transactions.RemoveRange(transacao);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> AddRangeAsync(List<Transacao> transactions)
            => await ExecuteAsync(async () =>
            {
                await _context.AddRangeAsync(transactions);
                await SaveChangesAsync();
                return true;
            });
    }
}
