using Fin.Domain.Models;
using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Repositories
{
    public interface ITransacaoRepository
    {
        public Task<Transacao> GetByIdAsync(string id, string userId, bool asNoTracking = false);
        public Task<List<Transacao>> GetByParentTransactionId(string parentTrancationId);
        Task<bool> TransactionsExistsByCategoryAsync(string userId, string categoryId);
        Task<(IEnumerable<Transacao> Items, int TotalCount)> GetPagedAsync(string userId, int page, int pageSize);
        Task<IEnumerable<Transacao>> GetByPeriodAsync(string userId, DateTime startDate, DateTime endDate);
        Task<List<SaldoMensalDTO>> GetValuesByMonth(string userId, DateTime dataInicial, DateTime dataFinal);
        public Task<bool> AddAsync(Transacao transaction);
        public Task<bool> AddRangeAsync(List<Transacao> transactions);
        public Task<bool> UpdateAsync(Transacao transaction);
        public Task<bool> DeleteAsync(Transacao transacao);
        public Task<bool> RemoveRangeAsync(List<Transacao> transacao);
        Task<decimal> GetSaldoTotal(string userId, DateTime date);
        Task<BalanceSummaryResponse> GetBalanceSummaryAsync(string userId, DateTime date, string? walletId = null);
        Task<Transacao?> GetByIdempotencyKeyAsync(string userId, string idempotencyKey);
        Task<decimal> GetRefundedAmountAsync(string relatedTransactionId);
        Task<bool> ReplaceTagsAsync(string transactionId, IEnumerable<string> tagIds);
    }
}
