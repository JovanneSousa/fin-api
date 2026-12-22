using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services.Shared;

public class WalletResolver : BaseService, IWalletResolver
{
    private readonly IWalletRepository _walletRepository;

    public WalletResolver(
        IWalletRepository walletRepository,
        INotificador notificador,
        ILogger<WalletResolver>? logger = null)
        : base(notificador, logger)
    {
        _walletRepository = walletRepository;
    }

    public async Task<string?> ResolveActiveWalletIdAsync(
        string? requestedWalletId,
        string userId,
        bool requireResult = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(requestedWalletId))
        {
            await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
            var defaultWallet = await ExecuteAsync(async () =>
                await _walletRepository.GetDefaultByUserIdAsync(userId, asNoTracking: true, ct));

            if (defaultWallet is null && requireResult)
                return RetornaErroProcessamento<string>("Carteira padrão não encontrada!");

            return defaultWallet?.Id;
        }

        var wallet = await ExecuteAsync(async () =>
            await _walletRepository.GetByIdAsync(requestedWalletId, userId, asNoTracking: true, ct));

        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<string>("Carteira inválida!");

        return wallet.Id;
    }
}
