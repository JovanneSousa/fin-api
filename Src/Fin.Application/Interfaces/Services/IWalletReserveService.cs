using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IWalletReserveService
{
    Task<WalletReserveResponse?> CreateReserveAsync(string walletId, CreateWalletReserveRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> UpdateReserveAsync(string walletId, string reserveId, UpdateWalletReserveRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> AllocateReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default);
    Task<WalletReserveResponse?> RedeemReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default);
    Task<bool> DeleteReserveAsync(string walletId, string reserveId, string userId, CancellationToken ct = default);
}
