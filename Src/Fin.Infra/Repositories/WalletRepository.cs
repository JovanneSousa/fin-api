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
            IQueryable<Wallet> query = _context.Wallets
                .Include(w => w.Cor)
                .Include(w => w.Icon);
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        });

    public async Task<IReadOnlyList<Wallet>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default)
        => await GetAllByUserIdAsync(userId, includeInactive: false, ct);

    public async Task<IReadOnlyList<Wallet>> GetAllByUserIdAsync(string userId, bool includeInactive = false, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.Wallets
                .AsNoTracking()
                .Include(w => w.Cor)
                .Include(w => w.Icon)
                .Where(w => w.UserId == userId);

            if (!includeInactive)
                query = query.Where(w => w.IsActive);

            return await query
                .OrderByDescending(w => w.IsDefault)
                .ThenByDescending(w => w.IsActive)
                .ThenBy(w => w.Name)
                .ToListAsync(ct);
        });

    public async Task<IReadOnlyList<Wallet>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Wallets
                .AsNoTracking()
                .Include(w => w.Cor)
                .Include(w => w.Icon)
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

    public async Task<bool> AddAsync(Wallet wallet, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Wallets.Add(wallet);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateAsync(Wallet wallet, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Wallets.Update(wallet);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> HasActiveCreditCardsAsync(string walletId, string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.CreditCards
                .AsNoTracking()
                .AnyAsync(c => c.UserId == userId && c.DefaultWalletId == walletId && c.IsActive, ct));

    public async Task<WalletReserve?> GetReserveByIdAsync(string reserveId, string walletId, string userId, bool asNoTracking = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<WalletReserve> query = _context.WalletReserves
                .Include(r => r.Cor)
                .Include(r => r.Icon);
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(
                r => r.Id == reserveId && r.WalletId == walletId && r.UserId == userId && r.IsActive, ct);
        });

    public async Task<WalletReserve?> GetReserveByIdForUserAsync(string reserveId, string userId, bool asNoTracking = true, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<WalletReserve> query = _context.WalletReserves;
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(
                r => r.Id == reserveId && r.UserId == userId && r.IsActive, ct);
        });

    public async Task<IReadOnlyList<WalletReserve>> GetActiveReservesByWalletIdAsync(string walletId, string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.WalletReserves
                .AsNoTracking()
                .Include(r => r.Cor)
                .Include(r => r.Icon)
                .Where(r => r.UserId == userId && r.WalletId == walletId && r.IsActive)
                .OrderBy(r => r.Name)
                .ToListAsync(ct));

    public async Task<IReadOnlyList<WalletReserve>> GetActiveReservesByUserIdAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.WalletReserves
                .AsNoTracking()
                .Include(r => r.Cor)
                .Include(r => r.Icon)
                .Where(r => r.UserId == userId && r.IsActive)
                .OrderBy(r => r.Name)
                .ToListAsync(ct));

    public async Task<bool> AddReserveAsync(WalletReserve reserve, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.WalletReserves.Add(reserve);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateReserveAsync(WalletReserve reserve, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.WalletReserves.Update(reserve);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> DeleteReserveAsync(WalletReserve reserve, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.WalletReserves.Remove(reserve);
            await SaveChangesAsync();
            return true;
        });
}
