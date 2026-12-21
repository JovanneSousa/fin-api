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

    public async Task<IReadOnlyList<InstallmentPlanResponse>> ListAsync(
        string userId,
        string? status = "active",
        string? competence = null,
        CancellationToken ct = default)
    {
        var plans = await ExecuteAsync(async () => await _planRepository.GetByUserIdAsync(userId, ct));
        if (plans is null)
            return Array.Empty<InstallmentPlanResponse>();

        var cleanCompetence = string.IsNullOrWhiteSpace(competence) ? null : competence.Trim();
        var currentCompetence = Transacao.FormatCompetence(DateTime.UtcNow);
        var normalizedStatus = string.IsNullOrWhiteSpace(status)
            ? (cleanCompetence is not null ? "all" : "active")
            : status.Trim().ToLowerInvariant();

        var filtered = plans.Where(plan =>
        {
            var settledCount = plan.Transactions.Count(t => t.Status == TransactionStatus.Settled);
            var isCompleted = plan.Status == InstallmentPlanStatus.Completed
                              || (plan.TotalInstallments > 0 && settledCount >= plan.TotalInstallments);

            if (cleanCompetence is not null)
            {
                var hasInCompetence = plan.Transactions.Any(t =>
                    t.Status != TransactionStatus.Cancelled && t.Competence == cleanCompetence);
                if (!hasInCompetence)
                    return false;
            }

            return normalizedStatus switch
            {
                "active" => plan.Status != InstallmentPlanStatus.Cancelled && !isCompleted,
                "completed" => isCompleted,
                "all" => true,
                _ => plan.Status != InstallmentPlanStatus.Cancelled && !isCompleted
            };
        });

        var targetCompetence = cleanCompetence ?? currentCompetence;
        return filtered.Select(p => ToResponse(p, targetCompetence: targetCompetence)).ToList();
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
        IEnumerable<Transacao>? transactionsOverride = null,
        string? targetCompetence = null)
    {
        var txs = (transactionsOverride ?? plan.Transactions).ToList();
        var settledCount = txs.Count(t => t.Status == TransactionStatus.Settled);
        var effectiveStatus = plan.Status == InstallmentPlanStatus.Cancelled
            ? InstallmentPlanStatus.Cancelled
            : (plan.TotalInstallments > 0 && settledCount >= plan.TotalInstallments
                ? InstallmentPlanStatus.Completed
                : plan.Status);

        var lastDate = txs.Count > 0
            ? txs.Max(t => t.DataMovimentacao)
            : plan.StartDate.AddMonths(Math.Max(0, plan.TotalInstallments - 1));

        int? competenceParcel = null;
        if (!string.IsNullOrWhiteSpace(targetCompetence))
        {
            competenceParcel = txs
                .FirstOrDefault(t => t.Status != TransactionStatus.Cancelled && t.Competence == targetCompetence)
                ?.ParcelaAtual;
        }

        return new InstallmentPlanResponse
        {
            Id = plan.Id,
            OriginalDescription = plan.OriginalDescription,
            TotalAmount = plan.TotalAmount,
            TotalInstallments = plan.TotalInstallments,
            SettledInstallments = settledCount,
            CompetenceInstallmentNumber = competenceParcel,
            StartDate = plan.StartDate,
            LastInstallmentDate = lastDate,
            CategoryId = plan.CategoryId,
            CategoryName = categoryNameOverride ?? plan.Category?.Name,
            WalletId = plan.WalletId,
            Status = effectiveStatus,
            CreatedAt = plan.CreatedAt
        };
    }
}
