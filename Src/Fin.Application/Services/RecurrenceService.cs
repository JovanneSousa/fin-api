using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Validations;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class RecurrenceService : BaseService, IRecurrenceService
{
    private readonly IRecurrenceRuleRepository _ruleRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ICategoriaRepository _categoriaRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICreditCardRepository? _creditCardRepository;
    private readonly IInvoiceRepository? _invoiceRepository;

    public RecurrenceService(
        IRecurrenceRuleRepository ruleRepository,
        ITransacaoRepository transacaoRepository,
        ICategoriaRepository categoriaRepository,
        IWalletRepository walletRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<RecurrenceService>? logger = null,
        ICreditCardRepository? creditCardRepository = null,
        IInvoiceRepository? invoiceRepository = null)
        : base(notificador, logger)
    {
        _ruleRepository = ruleRepository;
        _transacaoRepository = transacaoRepository;
        _categoriaRepository = categoriaRepository;
        _walletRepository = walletRepository;
        _unitOfWork = unitOfWork;
        _creditCardRepository = creditCardRepository;
        _invoiceRepository = invoiceRepository;
    }

    public async Task<IReadOnlyList<RecurrenceRuleResponse>> ListAsync(string userId, CancellationToken ct = default)
    {
        var rules = await ExecuteAsync(async () => await _ruleRepository.GetByUserIdAsync(userId, ct));
        if (rules is null)
            return Array.Empty<RecurrenceRuleResponse>();

        return rules.Select(r => ToResponse(r)).ToList();
    }

    public async Task<SubscriptionsSummaryResponse> GetSubscriptionsSummaryAsync(string userId, CancellationToken ct = default)
    {
        var rules = await ExecuteAsync(async () => await _ruleRepository.GetByUserIdAsync(userId, ct));
        if (rules is null)
            return new SubscriptionsSummaryResponse();

        var today = DateTime.UtcNow.Date;
        var horizon = today.AddMonths(12);
        var activeExpenses = rules
            .Where(r => r.Status == RecurrenceStatus.Active && r.Type == TransacaoType.Despesa)
            .ToList();

        var items = new List<SubscriptionItemSummaryResponse>(activeExpenses.Count);
        foreach (var rule in activeExpenses)
        {
            var monthlyEq = NormalizeMonthlyAmount(rule.CurrentAmount, rule.Frequency);
            var annualized = Math.Round(monthlyEq * 12m, 2);
            var nextDue = rule.ProjectOccurrences(today, horizon).FirstOrDefault().DueDate;

            items.Add(new SubscriptionItemSummaryResponse
            {
                RecurrenceRuleId = rule.Id,
                Title = rule.Title,
                CurrentAmount = rule.CurrentAmount,
                MonthlyEquivalent = monthlyEq,
                AnnualizedAmount = annualized,
                Frequency = rule.Frequency,
                CategoryId = rule.CategoryId,
                CategoryName = rule.Category?.Name,
                CreditCardId = rule.CreditCardId,
                WalletId = rule.WalletId,
                NextDueDate = nextDue == default ? null : nextDue
            });
        }

        return new SubscriptionsSummaryResponse
        {
            ActiveCount = items.Count,
            MonthlyTotal = Math.Round(items.Sum(i => i.MonthlyEquivalent), 2),
            AnnualizedTotal = Math.Round(items.Sum(i => i.AnnualizedAmount), 2),
            Items = items.OrderBy(i => i.NextDueDate ?? DateTime.MaxValue).ThenBy(i => i.Title).ToList()
        };
    }

    private static decimal NormalizeMonthlyAmount(decimal amount, RecurrenceFrequency frequency)
    {
        var raw = frequency switch
        {
            RecurrenceFrequency.Weekly => amount * 52m / 12m,
            RecurrenceFrequency.Biweekly => amount * 26m / 12m,
            RecurrenceFrequency.Monthly => amount,
            RecurrenceFrequency.Quarterly => amount / 3m,
            RecurrenceFrequency.Semiannual => amount / 6m,
            RecurrenceFrequency.Annual => amount / 12m,
            _ => amount
        };
        return Math.Round(raw, 2);
    }

    public async Task<IReadOnlyList<RecurrenceProjectionItemResponse>> GetProjectionAsync(
        string userId, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        if (startDate > endDate)
            return RetornaErroProcessamento<IReadOnlyList<RecurrenceProjectionItemResponse>>("A data de fim deve ser maior ou igual à data de início!")
                   ?? Array.Empty<RecurrenceProjectionItemResponse>();

        var rules = await ExecuteAsync(async () => await _ruleRepository.GetByUserIdAsync(userId, ct));
        if (rules is null)
            return Array.Empty<RecurrenceProjectionItemResponse>();

        var items = new List<RecurrenceProjectionItemResponse>();
        foreach (var rule in rules.Where(r => r.Status == RecurrenceStatus.Active))
        {
            foreach (var (dueDate, competence, amount) in rule.ProjectOccurrences(startDate, endDate))
            {
                items.Add(new RecurrenceProjectionItemResponse
                {
                    RecurrenceRuleId = rule.Id,
                    Title = rule.Title,
                    Type = rule.Type,
                    Amount = amount,
                    DueDate = dueDate,
                    Competence = competence,
                    CategoryId = rule.CategoryId,
                    WalletId = rule.WalletId
                });
            }
        }

        return items.OrderBy(i => i.DueDate).ThenBy(i => i.Title).ToList();
    }

    public async Task<RecurrenceRuleResponse?> CreateAsync(CreateRecurrenceRuleRequest request, string userId, CancellationToken ct = default)
    {
        var categoria = await ExecuteAsync(async () => await _categoriaRepository.GetByIdAsync(request.CategoryId, userId, asNoTracking: true));
        if (categoria is null || (!categoria.IsDefault && categoria.UserId != userId))
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Categoria inválida ou sem permissão!");

        if (categoria.Type != request.Type)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Tipo da categoria incompatível com o tipo da recorrência!");

        string? walletId = null;
        string? creditCardId = null;
        if (!string.IsNullOrWhiteSpace(request.CreditCardId))
        {
            if (request.Type != TransacaoType.Despesa)
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Assinatura em cartão de crédito deve ser do tipo Despesa!");

            if (_creditCardRepository is null)
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Módulo de cartões não configurado!");

            var card = await ExecuteAsync(async () => await _creditCardRepository.GetByIdAsync(request.CreditCardId, userId, asNoTracking: true, ct));
            if (card is null || !card.IsActive)
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Cartão de crédito inválido!");

            creditCardId = card.Id;
        }
        else
        {
            walletId = await ResolveWalletIdAsync(request.WalletId, userId, ct);
            if (walletId is null && _notificador.TemNotificacao())
                return null;
        }

        var now = DateTime.UtcNow;
        var rule = new RecurrenceRule
        {
            UserId = userId,
            Type = request.Type,
            Title = request.Title.Trim(),
            CurrentAmount = request.Amount,
            Frequency = request.Frequency,
            DayRule = request.DayRule,
            BillingDay = request.BillingDay,
            AutoSettle = request.AutoSettle,
            CategoryId = categoria.Id,
            WalletId = walletId,
            CreditCardId = creditCardId,
            Status = RecurrenceStatus.Active,
            StartDate = DateTime.SpecifyKind(request.StartDate, DateTimeKind.Utc),
            EndDate = request.EndDate.HasValue ? DateTime.SpecifyKind(request.EndDate.Value, DateTimeKind.Utc) : null,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (!ExecutarValidacao(new RecurrenceRuleValidation(), rule))
            return null;

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (!await ExecuteAsync(async () => await _ruleRepository.AddAsync(rule, ct)))
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao criar regra de recorrência!");

            // Materializa imediatamente se houver ocorrência no mês corrente
            await MaterializeCurrentMonthForRuleAsync(rule, now, ct);

            return ToResponse(rule, categoria.Name);
        }));
    }

    public async Task<RecurrenceRuleResponse?> UpdateAsync(string id, UpdateRecurrenceRuleRequest request, string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: true, ct));
        if (rule is null)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Regra de recorrência não encontrada!");

        var categoria = await ExecuteAsync(async () => await _categoriaRepository.GetByIdAsync(request.CategoryId, userId, asNoTracking: true));
        if (categoria is null || (!categoria.IsDefault && categoria.UserId != userId) || categoria.Type != rule.Type)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Categoria inválida para esta recorrência!");

        var walletId = await ResolveWalletIdAsync(request.WalletId ?? rule.WalletId, userId, ct);
        if (walletId is null && _notificador.TemNotificacao())
            return null;

        rule.Title = request.Title.Trim();
        rule.Frequency = request.Frequency;
        rule.DayRule = request.DayRule;
        rule.BillingDay = request.BillingDay;
        rule.AutoSettle = request.AutoSettle;
        rule.CategoryId = categoria.Id;
        rule.WalletId = walletId;
        rule.EndDate = request.EndDate.HasValue ? DateTime.SpecifyKind(request.EndDate.Value, DateTimeKind.Utc) : null;
        rule.UpdatedAt = DateTime.UtcNow;

        if (!ExecutarValidacao(new RecurrenceRuleValidation(), rule))
            return null;

        if (!await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct)))
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao atualizar recorrência!");

        return ToResponse(rule, categoria.Name);
    }

    public async Task<RecurrenceRuleResponse?> UpdateAmountAsync(string id, UpdateRecurrenceAmountRequest request, string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: true, ct));
        if (rule is null)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Regra de recorrência não encontrada!");

        if (request.NewAmount <= 0)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("O novo valor deve ser maior que zero!");

        if (rule.CurrentAmount == request.NewAmount)
            return ToResponse(rule);

        var history = rule.UpdateAmount(request.NewAmount, request.EffectiveFrom);

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (!await ExecuteAsync(async () => await _ruleRepository.AddAmountHistoryAsync(history, ct)))
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao registrar histórico de reajuste!");

            if (!await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct)))
                return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao atualizar valor da recorrência!");

            return ToResponse(rule);
        }));
    }

    public async Task<RecurrenceRuleResponse?> PauseAsync(string id, string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: true, ct));
        if (rule is null)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Regra de recorrência não encontrada!");

        if (rule.Status == RecurrenceStatus.Cancelled)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Não é possível pausar uma recorrência cancelada!");

        rule.Pause();
        if (!await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct)))
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao pausar recorrência!");

        return ToResponse(rule);
    }

    public async Task<RecurrenceRuleResponse?> ResumeAsync(string id, string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: true, ct));
        if (rule is null)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Regra de recorrência não encontrada!");

        if (rule.Status == RecurrenceStatus.Cancelled)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Não é possível reativar uma recorrência cancelada!");

        rule.Resume();
        if (!await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct)))
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao reativar recorrência!");

        return ToResponse(rule);
    }

    public async Task<RecurrenceRuleResponse?> CancelAsync(string id, string userId, DateTime? endDate = null, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: true, ct));
        if (rule is null)
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Regra de recorrência não encontrada!");

        rule.Cancel(endDate);
        if (!await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct)))
            return RetornaErroProcessamento<RecurrenceRuleResponse>("Falha ao cancelar recorrência!");

        return ToResponse(rule);
    }

    public async Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(async () => await _ruleRepository.GetByIdAsync(id, userId, includeHistory: false, ct));
        if (rule is null)
            return RetornaErroProcessamento<bool>("Regra de recorrência não encontrada!");

        if (!await ExecuteAsync(async () => await _ruleRepository.DeleteAsync(rule, ct)))
            return RetornaErroProcessamento<bool>("Falha ao excluir recorrência!");

        return true;
    }

    public async Task<int> GenerateDueTransactionsAsync(DateTime utcNow, CancellationToken ct = default)
    {
        var activeRules = await ExecuteAsync(async () => await _ruleRepository.GetAllActiveAsync(ct));
        if (activeRules is null || activeRules.Count == 0)
            return 0;

        var createdCount = 0;
        foreach (var rule in activeRules)
        {
            createdCount += await MaterializeCurrentMonthForRuleAsync(rule, utcNow, ct);
        }

        return createdCount;
    }

    private async Task<int> MaterializeCurrentMonthForRuleAsync(RecurrenceRule rule, DateTime utcNow, CancellationToken ct)
    {
        var monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthEnd = new DateTime(utcNow.Year, utcNow.Month, DateTime.DaysInMonth(utcNow.Year, utcNow.Month), 0, 0, 0, DateTimeKind.Utc);

        var occurrences = rule.ProjectOccurrences(monthStart, monthEnd);
        var created = 0;

        foreach (var (dueDate, competence, _) in occurrences)
        {
            var exists = await ExecuteAsync(async () => await _ruleRepository.ExistsCycleTransactionAsync(rule.Id, competence, ct));
            if (exists)
                continue;

            var tx = rule.CreateCycleTransaction(dueDate, competence, utcNow);
            Invoice? cardInvoice = null;
            if (!string.IsNullOrWhiteSpace(rule.CreditCardId) && _creditCardRepository is not null && _invoiceRepository is not null)
            {
                var card = await ExecuteAsync(async () => await _creditCardRepository.GetByIdAsync(rule.CreditCardId, rule.UserId, asNoTracking: true, ct));
                if (card is not null && card.IsActive)
                {
                    var cycle = BillingCycle.ResolveForPurchase(dueDate, card.ClosingDay, card.DueDay);
                    cardInvoice = await ExecuteAsync(async () => await _invoiceRepository.GetOrCreateForCycleAsync(card, cycle, ct));
                    tx.WalletId = null;
                    tx.InvoiceId = cardInvoice.Id;
                    tx.Status = TransactionStatus.Settled;
                }
            }

            if (await ExecuteAsync(async () => await _transacaoRepository.AddAsync(tx)))
            {
                if (cardInvoice is not null && _invoiceRepository is not null)
                {
                    var invItems = await ExecuteAsync(async () => await _invoiceRepository.GetTransactionsByInvoiceIdAsync(cardInvoice.Id, ct));
                    cardInvoice.RecalculateTotal(invItems);
                    await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(cardInvoice, ct));
                }

                rule.LastGeneratedCompetence = competence;
                rule.UpdatedAt = utcNow;
                await ExecuteAsync(async () => await _ruleRepository.UpdateAsync(rule, ct));
                created++;
            }
        }

        return created;
    }

    private async Task<string?> ResolveWalletIdAsync(string? requestedWalletId, string userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(requestedWalletId))
        {
            await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
            var defaultWallet = await ExecuteAsync(async () => await _walletRepository.GetDefaultByUserIdAsync(userId, asNoTracking: true, ct));
            return defaultWallet?.Id;
        }

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(requestedWalletId, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<string>("Carteira inválida!");

        return wallet.Id;
    }

    private static RecurrenceRuleResponse ToResponse(RecurrenceRule rule, string? categoryNameOverride = null) => new()
    {
        Id = rule.Id,
        Type = rule.Type,
        Title = rule.Title,
        CurrentAmount = rule.CurrentAmount,
        Frequency = rule.Frequency,
        DayRule = rule.DayRule,
        BillingDay = rule.BillingDay,
        AutoSettle = rule.AutoSettle,
        CategoryId = rule.CategoryId,
        CategoryName = categoryNameOverride ?? rule.Category?.Name,
        WalletId = rule.WalletId,
        CreditCardId = rule.CreditCardId,
        Status = rule.Status,
        StartDate = rule.StartDate,
        EndDate = rule.EndDate,
        LastGeneratedCompetence = rule.LastGeneratedCompetence,
        AmountHistory = rule.AmountHistory
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new RecurrenceAmountHistoryResponse
            {
                Id = h.Id,
                PreviousAmount = h.PreviousAmount,
                NewAmount = h.NewAmount,
                EffectiveFrom = h.EffectiveFrom,
                ChangedAt = h.ChangedAt
            }).ToList()
    };
}
