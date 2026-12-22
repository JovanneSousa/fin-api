using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Services;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class WalletService : BaseService, IWalletService
{
    private readonly IWalletRepository _walletRepository;
    private readonly ITransacaoRepository _transacaoRepository;

    public WalletService(
        IWalletRepository walletRepository,
        ITransacaoRepository transacaoRepository,
        INotificador notificador,
        ILogger<WalletService>? logger = null)
        : base(notificador, logger)
    {
        _walletRepository = walletRepository;
        _transacaoRepository = transacaoRepository;
    }

    public async Task<IReadOnlyList<WalletResponse>> GetActiveWalletsAsync(string userId, CancellationToken ct = default)
    {
        await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
        var wallets = await ExecuteAsync(async () => await _walletRepository.GetActiveByUserIdAsync(userId, ct));
        if (wallets is null)
            return Array.Empty<WalletResponse>();

        return await MapWithBalancesAsync(userId, wallets);
    }

    public async Task<IReadOnlyList<WalletResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default)
    {
        var normalized = TextNormalizer.Normalize(query);
        if (string.IsNullOrWhiteSpace(normalized))
            return await GetActiveWalletsAsync(userId, ct);

        await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
        var wallets = await ExecuteAsync(async () => await _walletRepository.SearchByNameOrNicknameAsync(userId, normalized, ct));
        if (wallets is null)
            return Array.Empty<WalletResponse>();

        return await MapWithBalancesAsync(userId, wallets);
    }

    public async Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));

    private async Task<IReadOnlyList<WalletResponse>> MapWithBalancesAsync(string userId, IReadOnlyList<Domain.Models.Wallet> wallets)
    {
        var now = DateTime.UtcNow;
        var nextMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

        var responses = new List<WalletResponse>(wallets.Count);
        foreach (var wallet in wallets)
        {
            var summary = await ExecuteAsync(
                async () => await _transacaoRepository.GetBalanceSummaryAsync(userId, nextMonthStart, wallet.Id));

            responses.Add(new WalletResponse
            {
                Id = wallet.Id,
                Name = wallet.Name,
                Nickname = wallet.Nickname,
                Type = wallet.Type,
                InitialBalance = wallet.InitialBalance,
                RealBalance = summary?.RealBalance ?? wallet.InitialBalance,
                ProjectedBalance = summary?.ProjectedBalance ?? wallet.InitialBalance,
                IsDefault = wallet.IsDefault,
                IsActive = wallet.IsActive,
                CorId = wallet.CorId,
                IconId = wallet.IconId
            });
        }

        return responses;
    }
}
