using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Validations;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class InstallmentService : BaseService, IInstallmentService
{
    private readonly IInstallmentPlanRepository _planRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ICategoriaRepository _categoriaRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly ITagRepository _tagRepository;
    private readonly IUnitOfWork _unitOfWork;

    public InstallmentService(
        IInstallmentPlanRepository planRepository,
        ITransacaoRepository transacaoRepository,
        ICategoriaRepository categoriaRepository,
        IWalletRepository walletRepository,
        ITagRepository tagRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<InstallmentService>? logger = null)
        : base(notificador, logger)
    {
        _planRepository = planRepository;
        _transacaoRepository = transacaoRepository;
        _categoriaRepository = categoriaRepository;
        _walletRepository = walletRepository;
        _tagRepository = tagRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<InstallmentPlanResponse>> ListAsync(string userId, CancellationToken ct = default)
    {
        var plans = await ExecuteAsync(async () => await _planRepository.GetByUserIdAsync(userId, ct));
        if (plans is null)
            return Array.Empty<InstallmentPlanResponse>();

        return plans.Select(p => ToResponse(p)).ToList();
    }

    public async Task<InstallmentPlanResponse?> CreateAsync(CreateInstallmentPlanRequest request, string userId, CancellationToken ct = default)
    {
        var categoria = await ExecuteAsync(async () => await _categoriaRepository.GetByIdAsync(request.CategoryId, userId, asNoTracking: true));
        if (categoria is null || (!categoria.IsDefault && categoria.UserId != userId))
            return RetornaErroProcessamento<InstallmentPlanResponse>("Categoria inválida ou sem permissão!");

        if (categoria.Type != TransacaoType.Despesa)
            return RetornaErroProcessamento<InstallmentPlanResponse>("Parcelamentos exigem uma categoria de despesa!");

        var walletId = request.WalletId;
        if (string.IsNullOrWhiteSpace(walletId))
        {
            await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
            var defaultWallet = await ExecuteAsync(async () => await _walletRepository.GetDefaultByUserIdAsync(userId, asNoTracking: true, ct));
            walletId = defaultWallet?.Id;
        }
        else
        {
            var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(walletId, userId, asNoTracking: true, ct));
            if (wallet is null || !wallet.IsActive)
                return RetornaErroProcessamento<InstallmentPlanResponse>("Carteira inválida!");
        }

        IReadOnlyList<string> validTagIds = Array.Empty<string>();
        if (request.TagIds is { Count: > 0 })
        {
            var foundTags = await ExecuteAsync(async () => await _tagRepository.GetByIdsAsync(userId, request.TagIds, ct));
            validTagIds = foundTags?.Select(t => t.Id).ToList() ?? new List<string>();
        }

        var now = DateTime.UtcNow;
        var plan = new InstallmentPlan
        {
            UserId = userId,
            OriginalDescription = Transacao.ExtrairTituloBaseParcela(request.Description),
            TotalAmount = request.TotalAmount,
            TotalInstallments = request.TotalInstallments,
            StartDate = DateTime.SpecifyKind(request.StartDate, DateTimeKind.Utc),
            CategoryId = categoria.Id,
            WalletId = walletId,
            Status = InstallmentPlanStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (!ExecutarValidacao(new InstallmentPlanValidation(), plan))
            return null;

        var transactions = plan.GenerateInstallments(request.FirstInstallmentStatus, request.Origin, validTagIds).ToList();

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (!await ExecuteAsync(async () => await _planRepository.AddAsync(plan, ct)))
                return RetornaErroProcessamento<InstallmentPlanResponse>("Falha ao salvar plano de parcelamento!");

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddRangeAsync(transactions)))
                return RetornaErroProcessamento<InstallmentPlanResponse>("Falha ao gerar parcelas!");

            return ToResponse(plan, categoria.Name, transactions);
        }));
    }

    public async Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        var plan = await ExecuteAsync(async () => await _planRepository.GetByIdAsync(id, userId, includeTransactions: true, ct));
        if (plan is null)
            return RetornaErroProcessamento<bool>("Plano de parcelamento não encontrado!");

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var children = plan.Transactions.ToList();
            if (children.Count > 0 && !await ExecuteAsync(async () => await _transacaoRepository.RemoveRangeAsync(children)))
                return RetornaErroProcessamento<bool>("Falha ao remover parcelas vinculadas!");

            if (!await ExecuteAsync(async () => await _planRepository.DeleteAsync(plan, ct)))
                return RetornaErroProcessamento<bool>("Falha ao remover plano de parcelamento!");

            return true;
        }));
    }

    private static InstallmentPlanResponse ToResponse(
        InstallmentPlan plan,
        string? categoryNameOverride = null,
        IEnumerable<Transacao>? transactionsOverride = null)
    {
        var txs = transactionsOverride ?? plan.Transactions;
        return new InstallmentPlanResponse
        {
            Id = plan.Id,
            OriginalDescription = plan.OriginalDescription,
            TotalAmount = plan.TotalAmount,
            TotalInstallments = plan.TotalInstallments,
            SettledInstallments = txs.Count(t => t.Status == TransactionStatus.Settled),
            StartDate = plan.StartDate,
            CategoryId = plan.CategoryId,
            CategoryName = categoryNameOverride ?? plan.Category?.Name,
            WalletId = plan.WalletId,
            Status = plan.Status,
            CreatedAt = plan.CreatedAt
        };
    }
}
