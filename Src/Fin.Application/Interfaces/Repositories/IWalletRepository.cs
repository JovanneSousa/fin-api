using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IWalletRepository
{
    Task<Wallet?> GetDefaultByUserIdAsync(string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<Wallet?> GetByIdAsync(string id, string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<IReadOnlyList<Wallet>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Wallet>> GetAllByUserIdAsync(string userId, bool includeInactive = false, CancellationToken ct = default);
    Task<IReadOnlyList<Wallet>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default);
    Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default);
    Task<decimal> GetTotalInitialBalanceAsync(string userId, CancellationToken ct = default);
    Task<bool> AddAsync(Wallet wallet, CancellationToken ct = default);
    Task<bool> UpdateAsync(Wallet wallet, CancellationToken ct = default);
    Task<bool> HasActiveCreditCardsAsync(string walletId, string userId, CancellationToken ct = default);

    // WalletReserves (Caixinhas)
    Task<WalletReserve?> GetReserveByIdAsync(string reserveId, string walletId, string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<WalletReserve?> GetReserveByIdForUserAsync(string reserveId, string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<IReadOnlyList<WalletReserve>> GetActiveReservesByWalletIdAsync(string walletId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<WalletReserve>> GetActiveReservesByUserIdAsync(string userId, CancellationToken ct = default);
    Task<bool> AddReserveAsync(WalletReserve reserve, CancellationToken ct = default);
    Task<bool> UpdateReserveAsync(WalletReserve reserve, CancellationToken ct = default);
    Task<bool> DeleteReserveAsync(WalletReserve reserve, CancellationToken ct = default);
}
