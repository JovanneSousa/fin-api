using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IWalletService
{
    Task<IReadOnlyList<WalletResponse>> GetActiveWalletsAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<WalletResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default);
    Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default);
}
