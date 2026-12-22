using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Validations;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class InstallmentService : BaseService, IInstallmentService
{
    private readonly IInstallmentPlanRepository _planRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ITagRepository _tagRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICategoryValidator _categoryValidator;
    private readonly IWalletResolver _walletResolver;
    private readonly IInvoiceAllocationService? _invoiceAllocation;

    public InstallmentService(
        IInstallmentPlanRepository planRepository,
        ITransacaoRepository transacaoRepository,
        ICategoriaRepository categoriaRepository,
        IWalletRepository walletRepository,
        ITagRepository tagRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<InstallmentService>? logger = null,
        ICreditCardRepository? creditCardRepository = null,
        IInvoiceRepository? invoiceRepository = null,
        ICategoryValidator? categoryValidator = null,
        IWalletResolver? walletResolver = null,
        IInvoiceAllocationService? invoiceAllocation = null)
        : base(notificador, logger)
    {
        _planRepository = planRepository;
        _transacaoRepository = transacaoRepository;
        _tagRepository = tagRepository;
        _unitOfWork = unitOfWork;
        _categoryValidator = categoryValidator ?? new CategoryValidator(categoriaRepository, notificador);
        _walletResolver = walletResolver ?? new WalletResolver(walletRepository, notificador);
        _invoiceAllocation = invoiceAllocation ?? (creditCardRepository is not null && invoiceRepository is not null
            ? new InvoiceAllocationService(creditCardRepository, invoiceRepository, notificador)
            : null);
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
            var settledCount = CountSettledInstallments(plan, plan.Transactions);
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
        var categoria = await _categoryValidator.ValidateAsync(request.CategoryId, userId, TransacaoType.Despesa, ct: ct);
        if (categoria is null)
            return null;

        CreditCard? creditCard = null;
        string? walletId = null;

        if (!string.IsNullOrWhiteSpace(request.CreditCardId))
        {
            if (_invoiceAllocation is null)
                return RetornaErroProcessamento<InstallmentPlanResponse>("Módulo de cartões de crédito não configurado!");

            creditCard = await _invoiceAllocation.ValidateActiveCardAsync(request.CreditCardId, userId, ct);
            if (creditCard is null)
                return null;
        }
        else
        {
            walletId = await _walletResolver.ResolveActiveWalletIdAsync(request.WalletId, userId, ct: ct);
            if (walletId is null && _notificador.TemNotificacao())
                return null;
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
            StartDate = DateTime.SpecifyKind(request.StartDate.Date, DateTimeKind.Utc),
            CategoryId = categoria.Id,
            WalletId = walletId,
            CreditCardId = creditCard?.Id,
            Status = InstallmentPlanStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (!ExecutarValidacao(new InstallmentPlanValidation(), plan))
            return null;

        var transactions = plan.GenerateInstallments(
            creditCard is not null ? TransactionStatus.Settled : request.FirstInstallmentStatus,
            request.Origin,
            validTagIds).ToList();

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            IReadOnlyList<string> affectedInvoiceIds = Array.Empty<string>();
            if (creditCard is not null && _invoiceAllocation is not null)
                affectedInvoiceIds = await _invoiceAllocation.AllocateSequentialAsync(creditCard, transactions, plan.StartDate, ct);

            if (!await ExecuteAsync(async () => await _planRepository.AddAsync(plan, ct)))
                return RetornaErroProcessamento<InstallmentPlanResponse>("Falha ao salvar plano de parcelamento!");

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddRangeAsync(transactions)))
                return RetornaErroProcessamento<InstallmentPlanResponse>("Falha ao gerar parcelas!");

            if (affectedInvoiceIds.Count > 0 && _invoiceAllocation is not null)
                await _invoiceAllocation.RecalculateInvoicesAsync(affectedInvoiceIds, userId, ct);

            return ToResponse(plan, categoria.Name, transactions, creditCardNameOverride: creditCard?.Nickname ?? creditCard?.Name);
        }));
    }

    public async Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        var plan = await ExecuteAsync(async () => await _planRepository.GetByIdAsync(id, userId, includeTransactions: true, ct));
        if (plan is null)
            return RetornaErroProcessamento<bool>("Plano de parcelamento não encontrado!");

        var children = plan.Transactions.ToList();
        var affectedInvoiceIds = children.Select(t => t.InvoiceId).ToList();

        if (_invoiceAllocation is not null &&
            !await _invoiceAllocation.EnsureInvoicesOpenAsync(
                affectedInvoiceIds,
                userId,
                "Não é possível excluir um parcelamento que possui parcelas em faturas fechadas ou pagas.",
                ct))
            return false;

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (children.Count > 0 && !await ExecuteAsync(async () => await _transacaoRepository.RemoveRangeAsync(children)))
                return RetornaErroProcessamento<bool>("Falha ao remover parcelas vinculadas!");

            if (!await ExecuteAsync(async () => await _planRepository.DeleteAsync(plan, ct)))
                return RetornaErroProcessamento<bool>("Falha ao remover plano de parcelamento!");

            if (_invoiceAllocation is not null)
                await _invoiceAllocation.RecalculateInvoicesAsync(affectedInvoiceIds, userId, ct);

            return true;
        }));
    }

    private static int CountSettledInstallments(InstallmentPlan plan, IEnumerable<Transacao> transactions)
    {
        if (!string.IsNullOrWhiteSpace(plan.CreditCardId))
        {
            return transactions.Count(t =>
                t.Status != TransactionStatus.Cancelled
                && t.Invoice is not null
                && t.Invoice.Status == InvoiceStatus.Paid);
        }

        return transactions.Count(t => t.Status == TransactionStatus.Settled);
    }

    private static InstallmentPlanResponse ToResponse(
        InstallmentPlan plan,
        string? categoryNameOverride = null,
        IEnumerable<Transacao>? transactionsOverride = null,
        string? targetCompetence = null,
        string? creditCardNameOverride = null)
    {
        var txs = (transactionsOverride ?? plan.Transactions).ToList();
        var settledCount = CountSettledInstallments(plan, txs);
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
            CreditCardId = plan.CreditCardId,
            CreditCardName = creditCardNameOverride ?? plan.CreditCard?.Nickname ?? plan.CreditCard?.Name,
            Status = effectiveStatus,
            CreatedAt = plan.CreatedAt
        };
    }
}
