using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IWalletService
{
    Task<IReadOnlyList<WalletResponse>> GetActiveWalletsAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<WalletResponse>> GetWalletsAsync(string userId, bool includeInactive = false, CancellationToken ct = default);
    Task<WalletResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<WalletResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default);
    Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default);
    Task<WalletResponse?> CreateAsync(CreateWalletRequest request, string userId, CancellationToken ct = default);
    Task<WalletResponse?> UpdateAsync(string id, UpdateWalletRequest request, string userId, CancellationToken ct = default);
    Task<WalletResponse?> SetDefaultAsync(string id, string userId, CancellationToken ct = default);
    Task<bool> ArchiveAsync(string id, string userId, CancellationToken ct = default);
    Task<TransferBetweenWalletsResponse?> TransferAsync(TransferBetweenWalletsRequest request, string userId, CancellationToken ct = default);
    Task<AdjustWalletBalanceResponse?> AdjustBalanceAsync(string id, AdjustWalletBalanceRequest request, string userId, CancellationToken ct = default);

    // WalletReserves (Caixinhas)
    Task<WalletReserveResponse?> CreateReserveAsync(string walletId, CreateWalletReserveRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> UpdateReserveAsync(string walletId, string reserveId, UpdateWalletReserveRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> AllocateReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> RedeemReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default);
    Task<bool> DeleteReserveAsync(string walletId, string reserveId, string userId, CancellationToken ct = default);
}
