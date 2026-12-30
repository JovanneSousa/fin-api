using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Services;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class WalletService : BaseService, IWalletService
{
    private readonly IWalletRepository _walletRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly IFallbackCategoryResolver? _fallbackCategoryResolver;
    private readonly IUnitOfWork? _unitOfWork;

    public WalletService(
        IWalletRepository walletRepository,
        ITransacaoRepository transacaoRepository,
        INotificador notificador,
        ICategoriaRepository? categoriaRepository = null,
        IUnitOfWork? unitOfWork = null,
        ILogger<WalletService>? logger = null,
        IFallbackCategoryResolver? fallbackCategoryResolver = null)
        : base(notificador, logger)
    {
        _walletRepository = walletRepository;
        _transacaoRepository = transacaoRepository;
        _unitOfWork = unitOfWork;
        _fallbackCategoryResolver = fallbackCategoryResolver
            ?? (categoriaRepository is not null ? new FallbackCategoryResolver(categoriaRepository, notificador) : null);
    }

    public async Task<IReadOnlyList<WalletResponse>> GetActiveWalletsAsync(string userId, CancellationToken ct = default)
        => await GetWalletsAsync(userId, includeInactive: false, ct);

    public async Task<IReadOnlyList<WalletResponse>> GetWalletsAsync(string userId, bool includeInactive = false, CancellationToken ct = default)
    {
        await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
        var wallets = await ExecuteAsync(async () => await _walletRepository.GetAllByUserIdAsync(userId, includeInactive, ct));
        if (wallets is null)
            return Array.Empty<WalletResponse>();

        return await MapWithBalancesAsync(userId, wallets, ct);
    }

    public async Task<WalletResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default)
    {
        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(id, userId, asNoTracking: true, ct));
        if (wallet is null)
            return RetornaErroProcessamento<WalletResponse>("Carteira não encontrada!");

        var mapped = await MapWithBalancesAsync(userId, new[] { wallet }, ct);
        return mapped.FirstOrDefault();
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

        return await MapWithBalancesAsync(userId, wallets, ct);
    }

    public async Task<bool> EnsureDefaultWalletAsync(string userId, CancellationToken ct = default)
        => await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));

    public async Task<WalletResponse?> CreateAsync(CreateWalletRequest request, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            return RetornaErroProcessamento<WalletResponse>("O nome da carteira deve ter pelo menos 2 caracteres!");

        await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));

        var now = DateTime.UtcNow;
        var wallet = new Wallet
        {
            UserId = userId,
            Type = request.Type,
            InitialBalance = decimal.Round(request.InitialBalance, 2, MidpointRounding.AwayFromZero),
            CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim(),
            IconId = string.IsNullOrWhiteSpace(request.IconId) ? null : request.IconId.Trim(),
            IsDefault = false,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        wallet.UpdateNames(request.Name, request.Nickname);

        if (!await ExecuteAsync(async () => await _walletRepository.AddAsync(wallet, ct)))
            return RetornaErroProcessamento<WalletResponse>("Falha ao criar a carteira!");

        return await GetByIdAsync(wallet.Id, userId, ct);
    }

    public async Task<WalletResponse?> UpdateAsync(string id, UpdateWalletRequest request, string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            return RetornaErroProcessamento<WalletResponse>("O nome da carteira deve ter pelo menos 2 caracteres!");

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (wallet is null)
            return RetornaErroProcessamento<WalletResponse>("Carteira não encontrada!");

        if (!wallet.IsActive)
            return RetornaErroProcessamento<WalletResponse>("Não é possível editar uma carteira arquivada!");

        wallet.UpdateNames(request.Name, request.Nickname);
        wallet.Type = request.Type;
        wallet.CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim();
        wallet.IconId = string.IsNullOrWhiteSpace(request.IconId) ? null : request.IconId.Trim();

        if (!await ExecuteAsync(async () => await _walletRepository.UpdateAsync(wallet, ct)))
            return RetornaErroProcessamento<WalletResponse>("Falha ao atualizar a carteira!");

        return await GetByIdAsync(wallet.Id, userId, ct);
    }

    public async Task<WalletResponse?> SetDefaultAsync(string id, string userId, CancellationToken ct = default)
    {
        var target = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (target is null)
            return RetornaErroProcessamento<WalletResponse>("Carteira não encontrada!");

        if (!target.IsActive)
            return RetornaErroProcessamento<WalletResponse>("Não é possível definir uma carteira arquivada como padrão!");

        if (target.IsDefault)
            return await GetByIdAsync(target.Id, userId, ct);

        return await ExecuteInTxAsync(async () =>
        {
            var currentDefault = await ExecuteAsync(async () => await _walletRepository.GetDefaultByUserIdAsync(userId, asNoTracking: false, ct));
            if (currentDefault is not null && currentDefault.Id != target.Id)
            {
                currentDefault.UnsetDefault();
                if (!await ExecuteAsync(async () => await _walletRepository.UpdateAsync(currentDefault, ct)))
                    return RetornaErroProcessamento<WalletResponse>("Falha ao atualizar a carteira padrão anterior!");
            }

            target.SetAsDefault();
            if (!await ExecuteAsync(async () => await _walletRepository.UpdateAsync(target, ct)))
                return RetornaErroProcessamento<WalletResponse>("Falha ao definir a nova carteira padrão!");

            return await GetByIdAsync(target.Id, userId, ct);
        });
    }

    public async Task<bool> ArchiveAsync(string id, string userId, CancellationToken ct = default)
    {
        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (wallet is null)
            return RetornaErroProcessamento<bool>("Carteira não encontrada!");

        if (!wallet.IsActive)
            return true;

        if (wallet.IsDefault)
            return RetornaErroProcessamento<bool>("Não é possível arquivar a carteira padrão. Defina outra carteira como padrão antes!");

        var hasActiveCards = await ExecuteAsync(async () => await _walletRepository.HasActiveCreditCardsAsync(wallet.Id, userId, ct));
        if (hasActiveCards)
            return RetornaErroProcessamento<bool>("Não é possível arquivar uma carteira vinculada como padrão de um cartão de crédito ativo!");

        var reserves = await ExecuteAsync(async () => await _walletRepository.GetActiveReservesByWalletIdAsync(wallet.Id, userId, ct));
        if (reserves is not null && reserves.Any(r => r.CurrentAmount > 0m))
            return RetornaErroProcessamento<bool>("Resgate o saldo de todas as caixinhas desta carteira antes de arquivá-la!");

        var realBalance = await GetWalletRealBalanceAsync(userId, wallet.Id);
        if (realBalance != 0m)
            return RetornaErroProcessamento<bool>($"Não é possível arquivar uma carteira com saldo diferente de zero ({realBalance:F2}). Transfira ou concilie o saldo antes!");

        wallet.Archive();
        return await ExecuteAsync(async () => await _walletRepository.UpdateAsync(wallet, ct));
    }

    public async Task<TransferBetweenWalletsResponse?> TransferAsync(TransferBetweenWalletsRequest request, string userId, CancellationToken ct = default)
    {
        var cleanIdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (cleanIdempotencyKey is not null)
        {
            var existingDebit = await ExecuteAsync(async () =>
                await _transacaoRepository.GetByIdempotencyKeyAsync(userId, $"{cleanIdempotencyKey}:out"));
            if (existingDebit is not null)
            {
                var existingCredit = !string.IsNullOrWhiteSpace(existingDebit.RelatedTransactionId)
                    ? await ExecuteAsync(async () => await _transacaoRepository.GetByIdAsync(existingDebit.RelatedTransactionId, userId, asNoTracking: true))
                    : await ExecuteAsync(async () => await _transacaoRepository.GetByIdempotencyKeyAsync(userId, $"{cleanIdempotencyKey}:in"));

                var existingSourceWallet = !string.IsNullOrWhiteSpace(existingDebit.WalletId)
                    ? await GetByIdAsync(existingDebit.WalletId, userId, ct)
                    : null;
                var existingDestWallet = existingCredit is not null && !string.IsNullOrWhiteSpace(existingCredit.WalletId)
                    ? await GetByIdAsync(existingCredit.WalletId, userId, ct)
                    : null;

                return new TransferBetweenWalletsResponse
                {
                    DebitTransactionId = existingDebit.Id,
                    CreditTransactionId = existingCredit?.Id ?? string.Empty,
                    SourceWallet = existingSourceWallet ?? new WalletResponse { Id = existingDebit.WalletId ?? request.SourceWalletId },
                    DestinationWallet = existingDestWallet ?? new WalletResponse { Id = existingCredit?.WalletId ?? request.DestinationWalletId }
                };
            }
        }

        if (request.Amount <= 0m)
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("O valor da transferência deve ser maior que zero!");

        if (string.IsNullOrWhiteSpace(request.SourceWalletId) || string.IsNullOrWhiteSpace(request.DestinationWalletId))
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Informe as carteiras de origem e destino!");

        if (request.SourceWalletId == request.DestinationWalletId)
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("A carteira de origem e a de destino devem ser diferentes!");

        var source = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(request.SourceWalletId, userId, asNoTracking: true, ct));
        if (source is null || !source.IsActive)
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Carteira de origem não encontrada ou inativa!");

        var destination = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(request.DestinationWalletId, userId, asNoTracking: true, ct));
        if (destination is null || !destination.IsActive)
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Carteira de destino não encontrada ou inativa!");

        var amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        var sourceAvailableBalance = await GetWalletAvailableBalanceAsync(userId, source.Id, ct);
        if (amount > sourceAvailableBalance)
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>(
                $"Saldo livre insuficiente na carteira de origem ({sourceAvailableBalance:F2}) para transferir {amount:F2}. Resgate valores das caixinhas antes se necessário!");

        var fallbackCategoryId = _fallbackCategoryResolver is not null
            ? await _fallbackCategoryResolver.ResolveFallbackCategoryIdAsync(userId, nature: TransactionNature.Transfer, ct: ct)
            : null;
        if (string.IsNullOrWhiteSpace(fallbackCategoryId))
            return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Nenhuma categoria disponível para registrar a transferência!");

        var movementDate = NormalizeUtcDate(request.Date);
        var competence = Transacao.FormatCompetence(movementDate);
        var suffix = string.IsNullOrWhiteSpace(request.Description) ? string.Empty : $" — {request.Description.Trim()}";
        var sourceLabel = source.Nickname ?? source.Name;
        var destLabel = destination.Nickname ?? destination.Name;
        var now = DateTime.UtcNow;

        return await ExecuteInTxAsync(async () =>
        {
            var debitTx = new Transacao
            {
                UserId = userId,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.Transfer,
                Status = TransactionStatus.Settled,
                Origin = EntryOrigin.ManualWeb,
                Titulo = TruncateTitle($"Transferência para {destLabel}{suffix}"),
                Valor = amount,
                CategoriaId = fallbackCategoryId,
                WalletId = source.Id,
                DataMovimentacao = movementDate,
                Competence = competence,
                IdempotencyKey = cleanIdempotencyKey is null ? null : $"{cleanIdempotencyKey}:out",
                IsRecurring = false,
                CreatedAt = now,
                UpdatedAt = now
            };

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddAsync(debitTx)))
                return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Falha ao registrar saída da transferência!");

            var creditTx = new Transacao
            {
                UserId = userId,
                Type = TransacaoType.Renda,
                Nature = TransactionNature.Transfer,
                Status = TransactionStatus.Settled,
                Origin = EntryOrigin.ManualWeb,
                Titulo = TruncateTitle($"Transferência de {sourceLabel}{suffix}"),
                Valor = amount,
                CategoriaId = fallbackCategoryId,
                WalletId = destination.Id,
                RelatedTransactionId = debitTx.Id,
                DataMovimentacao = movementDate,
                Competence = competence,
                IdempotencyKey = cleanIdempotencyKey is null ? null : $"{cleanIdempotencyKey}:in",
                IsRecurring = false,
                CreatedAt = now,
                UpdatedAt = now
            };

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddAsync(creditTx)))
                return RetornaErroProcessamento<TransferBetweenWalletsResponse>("Falha ao registrar entrada da transferência!");

            debitTx.RelatedTransactionId = creditTx.Id;
            await ExecuteAsync(async () => await _transacaoRepository.UpdateAsync(debitTx));

            var updatedSource = await GetByIdAsync(source.Id, userId, ct);
            var updatedDest = await GetByIdAsync(destination.Id, userId, ct);

            return new TransferBetweenWalletsResponse
            {
                DebitTransactionId = debitTx.Id,
                CreditTransactionId = creditTx.Id,
                SourceWallet = updatedSource ?? new WalletResponse { Id = source.Id },
                DestinationWallet = updatedDest ?? new WalletResponse { Id = destination.Id }
            };
        });
    }

    public async Task<AdjustWalletBalanceResponse?> AdjustBalanceAsync(string id, AdjustWalletBalanceRequest request, string userId, CancellationToken ct = default)
    {
        var cleanIdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (cleanIdempotencyKey is not null)
        {
            var existingAdjustment = await ExecuteAsync(async () =>
                await _transacaoRepository.GetByIdempotencyKeyAsync(userId, cleanIdempotencyKey));
            if (existingAdjustment is not null)
            {
                var existingWalletId = existingAdjustment.WalletId ?? id;
                var existingWallet = await GetByIdAsync(existingWalletId, userId, ct);
                var existingDelta = existingAdjustment.Type == TransacaoType.Renda
                    ? existingAdjustment.Valor
                    : -existingAdjustment.Valor;

                return new AdjustWalletBalanceResponse
                {
                    AdjustmentTransactionId = existingAdjustment.Id,
                    Delta = existingDelta,
                    Wallet = existingWallet ?? new WalletResponse { Id = existingWalletId }
                };
            }
        }

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(id, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<AdjustWalletBalanceResponse>("Carteira não encontrada ou inativa!");

        var targetBalance = decimal.Round(request.TargetRealBalance, 2, MidpointRounding.AwayFromZero);
        var reserves = await ExecuteAsync(async () => await _walletRepository.GetActiveReservesByWalletIdAsync(wallet.Id, userId, ct))
                       ?? Array.Empty<WalletReserve>();
        var reservedBalance = reserves.Sum(r => r.CurrentAmount);
        if (targetBalance < reservedBalance)
            return RetornaErroProcessamento<AdjustWalletBalanceResponse>(
                $"O saldo alvo ({targetBalance:F2}) não pode ser menor que o total reservado em caixinhas ({reservedBalance:F2}). Resgate valores das caixinhas antes!");

        var currentRealBalance = await GetWalletRealBalanceAsync(userId, wallet.Id);
        var delta = decimal.Round(targetBalance - currentRealBalance, 2, MidpointRounding.AwayFromZero);

        if (delta == 0m)
        {
            var currentWallet = await GetByIdAsync(wallet.Id, userId, ct);
            return new AdjustWalletBalanceResponse
            {
                AdjustmentTransactionId = null,
                Delta = 0m,
                Wallet = currentWallet ?? new WalletResponse { Id = wallet.Id }
            };
        }

        var fallbackCategoryId = _fallbackCategoryResolver is not null
            ? await _fallbackCategoryResolver.ResolveFallbackCategoryIdAsync(userId, nature: TransactionNature.BalanceAdjustment, ct: ct)
            : null;
        if (string.IsNullOrWhiteSpace(fallbackCategoryId))
            return RetornaErroProcessamento<AdjustWalletBalanceResponse>("Nenhuma categoria disponível para registrar o ajuste de saldo!");

        var movementDate = NormalizeUtcDate(request.Date);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Conciliação de saldo" : request.Reason.Trim();
        var now = DateTime.UtcNow;

        var adjustmentTx = new Transacao
        {
            UserId = userId,
            Type = delta > 0m ? TransacaoType.Renda : TransacaoType.Despesa,
            Nature = TransactionNature.BalanceAdjustment,
            Status = TransactionStatus.Settled,
            Origin = EntryOrigin.ManualWeb,
            Titulo = TruncateTitle($"Ajuste de saldo ({wallet.Nickname ?? wallet.Name}) — {reason}"),
            Valor = Math.Abs(delta),
            CategoriaId = fallbackCategoryId,
            WalletId = wallet.Id,
            DataMovimentacao = movementDate,
            Competence = Transacao.FormatCompetence(movementDate),
            IdempotencyKey = cleanIdempotencyKey,
            IsRecurring = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (!await ExecuteAsync(async () => await _transacaoRepository.AddAsync(adjustmentTx)))
            return RetornaErroProcessamento<AdjustWalletBalanceResponse>("Falha ao registrar o ajuste de saldo!");

        var updatedWallet = await GetByIdAsync(wallet.Id, userId, ct);
        return new AdjustWalletBalanceResponse
        {
            AdjustmentTransactionId = adjustmentTx.Id,
            Delta = delta,
            Wallet = updatedWallet ?? new WalletResponse { Id = wallet.Id }
        };
    }

    private async Task<IReadOnlyList<WalletResponse>> MapWithBalancesAsync(string userId, IReadOnlyList<Wallet> wallets, CancellationToken ct)
    {
        var nextMonthStart = GetNextMonthStartUtc();
        var allReserves = await ExecuteAsync(async () => await _walletRepository.GetActiveReservesByUserIdAsync(userId, ct))
                          ?? Array.Empty<WalletReserve>();
        var reservesByWallet = allReserves
            .GroupBy(r => r.WalletId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var responses = new List<WalletResponse>(wallets.Count);
        foreach (var wallet in wallets)
        {
            var summary = await ExecuteAsync(
                async () => await _transacaoRepository.GetBalanceSummaryAsync(userId, nextMonthStart, wallet.Id));

            var realBalance = summary?.RealBalance ?? wallet.InitialBalance;
            var projectedBalance = summary?.ProjectedBalance ?? wallet.InitialBalance;
            var walletReserves = reservesByWallet.TryGetValue(wallet.Id, out var list)
                ? list.Select(WalletReserveService.MapReserve).ToList()
                : new List<WalletReserveResponse>();
            var reservedBalance = walletReserves.Sum(r => r.CurrentAmount);

            responses.Add(new WalletResponse
            {
                Id = wallet.Id,
                Name = wallet.Name,
                Nickname = wallet.Nickname,
                Type = wallet.Type,
                InitialBalance = wallet.InitialBalance,
                RealBalance = realBalance,
                ReservedBalance = reservedBalance,
                AvailableBalance = decimal.Round(realBalance - reservedBalance, 2, MidpointRounding.AwayFromZero),
                ProjectedBalance = projectedBalance,
                IsDefault = wallet.IsDefault,
                IsActive = wallet.IsActive,
                CorId = wallet.CorId,
                ColorHex = wallet.Cor?.Url,
                IconId = wallet.IconId,
                IconName = wallet.Icon?.Url ?? wallet.Icon?.Name,
                Reserves = walletReserves
            });
        }

        return responses;
    }

    private async Task<decimal> GetWalletRealBalanceAsync(string userId, string walletId)
    {
        var summary = await ExecuteAsync(
            async () => await _transacaoRepository.GetBalanceSummaryAsync(userId, GetNextMonthStartUtc(), walletId));
        return summary?.RealBalance ?? 0m;
    }

    private async Task<decimal> GetWalletAvailableBalanceAsync(string userId, string walletId, CancellationToken ct)
    {
        var realBalance = await GetWalletRealBalanceAsync(userId, walletId);
        var reserves = await ExecuteAsync(async () => await _walletRepository.GetActiveReservesByWalletIdAsync(walletId, userId, ct))
                       ?? Array.Empty<WalletReserve>();
        var reserved = reserves.Sum(r => r.CurrentAmount);
        return decimal.Round(realBalance - reserved, 2, MidpointRounding.AwayFromZero);
    }

    private async Task<TResult?> ExecuteInTxAsync<TResult>(Func<Task<TResult?>> action)
    {
        if (_unitOfWork is not null)
            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(action));

        return await action();
    }

    private static DateTime GetNextMonthStartUtc()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
    }

    private static DateTime NormalizeUtcDate(DateTime? date)
    {
        if (!date.HasValue || date.Value == default)
            return DateTime.UtcNow;

        return date.Value.Kind == DateTimeKind.Utc
            ? date.Value
            : DateTime.SpecifyKind(date.Value, DateTimeKind.Utc);
    }

    private static string TruncateTitle(string title)
    {
        var trimmed = title.Trim();
        return trimmed.Length <= Transacao.MaxTituloLength
            ? trimmed
            : trimmed[..Transacao.MaxTituloLength].TrimEnd();
    }
}
