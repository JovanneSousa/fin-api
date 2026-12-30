using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class WalletReserveService : BaseService, IWalletReserveService
{
    private readonly IWalletRepository _walletRepository;
    private readonly ITransacaoRepository _transacaoRepository;

    public WalletReserveService(
        IWalletRepository walletRepository,
        ITransacaoRepository transacaoRepository,
        INotificador notificador,
        ILogger<WalletReserveService>? logger = null)
        : base(notificador, logger)
    {
        _walletRepository = walletRepository;
        _transacaoRepository = transacaoRepository;
    }

    public async Task<WalletReserveResponse?> CreateReserveAsync(string walletId, CreateWalletReserveRequest request, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            return RetornaErroProcessamento<WalletReserveResponse>("O nome da caixinha deve ter pelo menos 2 caracteres!");

        if (request.TargetAmount.HasValue && request.TargetAmount.Value <= 0m)
            return RetornaErroProcessamento<WalletReserveResponse>("O valor alvo da caixinha deve ser maior que zero!");

        if (request.InitialAmount < 0m)
            return RetornaErroProcessamento<WalletReserveResponse>("O valor inicial da caixinha não pode ser negativo!");

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(walletId, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<WalletReserveResponse>("Carteira não encontrada ou inativa!");

        var initialAmount = decimal.Round(request.InitialAmount, 2, MidpointRounding.AwayFromZero);
        if (initialAmount > 0m)
        {
            var available = await GetWalletAvailableBalanceAsync(userId, wallet.Id, ct);
            if (initialAmount > available)
                return RetornaErroProcessamento<WalletReserveResponse>(
                    $"Saldo livre insuficiente na carteira ({available:F2}) para alocar {initialAmount:F2} na caixinha!");
        }

        var now = DateTime.UtcNow;
        var reserve = new WalletReserve
        {
            UserId = userId,
            WalletId = wallet.Id,
            CurrentAmount = initialAmount,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        reserve.UpdateDetails(request.Name, request.TargetAmount, request.CorId, request.IconId);

        if (!await ExecuteAsync(async () => await _walletRepository.AddReserveAsync(reserve, ct)))
            return RetornaErroProcessamento<WalletReserveResponse>("Falha ao criar a caixinha!");

        if (initialAmount > 0m)
        {
            var initialMovement = WalletReserveMovement.Create(
                userId, wallet.Id, reserve.Id, ReserveMovementType.Allocate, initialAmount, now);
            await ExecuteAsync(async () => await _walletRepository.AddReserveMovementAsync(initialMovement, ct));
        }

        var saved = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserve.Id, wallet.Id, userId, asNoTracking: true, ct));
        return MapReserve(saved ?? reserve);
    }

    public async Task<WalletReserveResponse?> UpdateReserveAsync(string walletId, string reserveId, UpdateWalletReserveRequest request, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            return RetornaErroProcessamento<WalletReserveResponse>("O nome da caixinha deve ter pelo menos 2 caracteres!");

        if (request.TargetAmount.HasValue && request.TargetAmount.Value <= 0m)
            return RetornaErroProcessamento<WalletReserveResponse>("O valor alvo da caixinha deve ser maior que zero!");

        var reserve = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserveId, walletId, userId, asNoTracking: false, ct));
        if (reserve is null)
            return RetornaErroProcessamento<WalletReserveResponse>("Caixinha não encontrada!");

        reserve.UpdateDetails(request.Name, request.TargetAmount, request.CorId, request.IconId);

        if (!await ExecuteAsync(async () => await _walletRepository.UpdateReserveAsync(reserve, ct)))
            return RetornaErroProcessamento<WalletReserveResponse>("Falha ao atualizar a caixinha!");

        var reloaded = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserve.Id, walletId, userId, asNoTracking: true, ct));
        return MapReserve(reloaded ?? reserve);
    }

    public async Task<WalletReserveResponse?> AllocateReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default)
    {
        if (request.Amount <= 0m)
            return RetornaErroProcessamento<WalletReserveResponse>("O valor de alocação deve ser maior que zero!");

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(walletId, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<WalletReserveResponse>("Carteira não encontrada ou inativa!");

        var reserve = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserveId, walletId, userId, asNoTracking: false, ct));
        if (reserve is null)
            return RetornaErroProcessamento<WalletReserveResponse>("Caixinha não encontrada!");

        var amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        var available = await GetWalletAvailableBalanceAsync(userId, wallet.Id, ct);
        if (amount > available)
            return RetornaErroProcessamento<WalletReserveResponse>(
                $"Saldo livre insuficiente na carteira ({available:F2}) para alocar {amount:F2}!");

        reserve.Allocate(amount);
        if (!await ExecuteAsync(async () => await _walletRepository.UpdateReserveAsync(reserve, ct)))
            return RetornaErroProcessamento<WalletReserveResponse>("Falha ao alocar valor na caixinha!");

        var allocateMovement = WalletReserveMovement.Create(
            userId, wallet.Id, reserve.Id, ReserveMovementType.Allocate, amount);
        await ExecuteAsync(async () => await _walletRepository.AddReserveMovementAsync(allocateMovement, ct));

        return MapReserve(reserve);
    }

    public async Task<WalletReserveResponse?> RedeemReserveAsync(string walletId, string reserveId, WalletReserveMovementRequest request, string userId, CancellationToken ct = default)
    {
        if (request.Amount <= 0m)
            return RetornaErroProcessamento<WalletReserveResponse>("O valor de resgate deve ser maior que zero!");

        var reserve = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserveId, walletId, userId, asNoTracking: false, ct));
        if (reserve is null)
            return RetornaErroProcessamento<WalletReserveResponse>("Caixinha não encontrada!");

        var amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        if (amount > reserve.CurrentAmount)
            return RetornaErroProcessamento<WalletReserveResponse>(
                $"O valor de resgate ({amount:F2}) não pode exceder o saldo atual da caixinha ({reserve.CurrentAmount:F2})!");

        reserve.Redeem(amount);
        if (!await ExecuteAsync(async () => await _walletRepository.UpdateReserveAsync(reserve, ct)))
            return RetornaErroProcessamento<WalletReserveResponse>("Falha ao resgatar valor da caixinha!");

        var redeemMovement = WalletReserveMovement.Create(
            userId, walletId, reserve.Id, ReserveMovementType.Redeem, amount);
        await ExecuteAsync(async () => await _walletRepository.AddReserveMovementAsync(redeemMovement, ct));

        return MapReserve(reserve);
    }

    public async Task<bool> DeleteReserveAsync(string walletId, string reserveId, string userId, CancellationToken ct = default)
    {
        var reserve = await ExecuteAsync(async () => await _walletRepository.GetReserveByIdAsync(reserveId, walletId, userId, asNoTracking: false, ct));
        if (reserve is null)
            return RetornaErroProcessamento<bool>("Caixinha não encontrada!");

        if (reserve.CurrentAmount > 0m)
            return RetornaErroProcessamento<bool>("Resgate todo o saldo da caixinha antes de excluí-la!");

        return await ExecuteAsync(async () => await _walletRepository.DeleteReserveAsync(reserve, ct));
    }

    internal static WalletReserveResponse MapReserve(WalletReserve reserve) => new()
    {
        Id = reserve.Id,
        WalletId = reserve.WalletId,
        Name = reserve.Name,
        CurrentAmount = reserve.CurrentAmount,
        TargetAmount = reserve.TargetAmount,
        ProgressPercentage = reserve.CalculateProgressPercentage(),
        CorId = reserve.CorId,
        ColorHex = reserve.Cor?.Url,
        IconId = reserve.IconId,
        IconName = reserve.Icon?.Url ?? reserve.Icon?.Name,
        IsActive = reserve.IsActive
    };

    private async Task<decimal> GetWalletAvailableBalanceAsync(string userId, string walletId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var nextMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        var summary = await ExecuteAsync(
            async () => await _transacaoRepository.GetBalanceSummaryAsync(userId, nextMonthStart, walletId));
        var realBalance = summary?.RealBalance ?? 0m;
        var reserves = await ExecuteAsync(async () => await _walletRepository.GetActiveReservesByWalletIdAsync(walletId, userId, ct))
                       ?? Array.Empty<WalletReserve>();
        var reserved = reserves.Sum(r => r.CurrentAmount);
        return decimal.Round(realBalance - reserved, 2, MidpointRounding.AwayFromZero);
    }
}
