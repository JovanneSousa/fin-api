using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IWalletRepository
{
    Task<Wallet?> GetDefaultByUserIdAsync(string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<Wallet?> GetByIdAsync(string id, string userId, bool asNoTracking = true, CancellationToken ct = default);
    Task<IReadOnlyList<Wallet>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Wallet>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default);
    Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default);
    Task<decimal> GetTotalInitialBalanceAsync(string userId, CancellationToken ct = default);
}
