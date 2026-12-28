using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;

namespace Fin.Application.Interfaces.Services
{
    public interface ITransacaoService 
    {
        Task<decimal> GetSaldoTotalAsync(string userId);
        Task<BalanceSummaryResponse> GetBalanceSummaryAsync(string userId, string? walletId = null);
        Task<PagedResultDTO<TransacaoDTO>> ListTransactionsAsync(string userId, int page = 1, int pageSize = 50, string? walletId = null);
        Task<TransacaoDTO> GetTransactionAsync(string id, string userId);
        Task<IEnumerable<TransacaoDTO>> ListTransactionsByPeriodAsync(string userId, DateTime? startDate, DateTime? endDate, string? walletId = null);
        Task<IEnumerable<SaldoMensalDTO>> GetValuesByMonth(string userId, DateTime? startDate, DateTime? endDate);
        Task<TransacaoDTO> CreateTransactionAsync(TransactionRequest transacao, string userId, string? idempotencyKey = null);
        Task<TransacaoDTO> UpdateTransactionAsync(string id, TransacaoDTO transacao, string userId);
        Task<TransacaoDTO?> SettleTransactionAsync(string id, string userId);
        Task<TransacaoDTO?> CreateRefundAsync(CreateRefundRequest request, string userId, string? idempotencyKey = null);
        Task<bool> DeleteTransactionAsync(string id, string usuarioId);
    }
}
