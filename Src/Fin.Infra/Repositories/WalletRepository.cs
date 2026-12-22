using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class WalletRepository : BaseRepository, IWalletRepository
{
    public WalletRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<Wallet?> GetDefaultByUserIdAsync(string userId, bool asNoTracking = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<Wallet> query = _context.Wallets;
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(w => w.UserId == userId && w.IsDefault && w.IsActive, ct);
        });

    public async Task<Wallet?> GetByIdAsync(string id, string userId, bool asNoTracking = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<Wallet> query = _context.Wallets;
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        });

    public async Task<IReadOnlyList<Wallet>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Wallets
                .AsNoTracking()
                .Where(w => w.UserId == userId && w.IsActive)
                .OrderByDescending(w => w.IsDefault)
                .ThenBy(w => w.Name)
                .ToListAsync(ct));

    public async Task<IReadOnlyList<Wallet>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Wallets
                .AsNoTracking()
                .Where(w => w.UserId == userId && w.IsActive &&
                            (w.NormalizedName.Contains(normalizedQuery) ||
                             (w.NormalizedNickname != null && w.NormalizedNickname.Contains(normalizedQuery))))
                .OrderByDescending(w => w.IsDefault)
                .ThenBy(w => w.Name)
                .ToListAsync(ct));

    public async Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var exists = await _context.Wallets
                .AsNoTracking()
                .AnyAsync(w => w.UserId == userId && w.IsDefault, ct);

            if (exists)
                return true;

            var defaultWallet = Wallet.CreateDefault(userId);
            _context.Wallets.Add(defaultWallet);
            try
            {
                await _context.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException)
            {
                _context.Entry(defaultWallet).State = EntityState.Detached;
                var nowExists = await _context.Wallets
                    .AsNoTracking()
                    .AnyAsync(w => w.UserId == userId && w.IsDefault, ct);
                if (nowExists)
                    return true;
                throw;
            }
        });

    public async Task<decimal> GetTotalInitialBalanceAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Wallets
                .AsNoTracking()
                .Where(w => w.UserId == userId && w.IsActive)
                .SumAsync(w => (decimal?)w.InitialBalance ?? 0m, ct));
}
