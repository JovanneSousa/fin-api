using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class BudgetService : BaseService, IBudgetService
{
    private readonly ICategoryBudgetRepository _budgetRepository;
    private readonly IReportQueryRepository _reportQueryRepository;
    private readonly ICategoryValidator _categoryValidator;
    private readonly IUnitOfWork _unitOfWork;

    public BudgetService(
        ICategoryBudgetRepository budgetRepository,
        IReportQueryRepository reportQueryRepository,
        ICategoryValidator categoryValidator,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<BudgetService>? logger = null)
        : base(notificador, logger)
    {
        _budgetRepository = budgetRepository;
        _reportQueryRepository = reportQueryRepository;
        _categoryValidator = categoryValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<MonthlyBudgetsResponse?> GetMonthlyBudgetsAsync(
        string userId,
        string? competence = null,
        CancellationToken ct = default)
    {
        var targetCompetence = CompetenceExpenseHelper.ResolveCompetence(competence);
        if (!MonthlySnapshotService.TryParseCompetence(targetCompetence, out var year, out var month))
            return RetornaErroProcessamento<MonthlyBudgetsResponse>("Competência inválida! Use o formato YYYY-MM.");

        var budgets = await ExecuteAsync(() =>
            _budgetRepository.GetByCompetenceAsync(userId, targetCompetence, asNoTracking: true, includeCategoryDetails: true, ct))
            ?? Array.Empty<CategoryBudget>();

        // Evita query de transações quando não há nenhum orçamento cadastrado na competência
        if (budgets.Count == 0)
        {
            return new MonthlyBudgetsResponse
            {
                Competence = targetCompetence,
                Items = Array.Empty<CategoryBudgetItemResponse>()
            };
        }

        var spentByCategory = await GetNetExpenseByCategoryAsync(userId, year, month, categoryId: null, ct);

        var items = budgets
            .Select(b => MapBudgetItem(b, spentByCategory.TryGetValue(b.CategoryId, out var spent) ? spent : 0m))
            .ToList();

        var totalPlanned = CompetenceExpenseHelper.RoundMoney(items.Sum(i => i.PlannedAmount));
        var totalSpent = CompetenceExpenseHelper.RoundMoney(items.Sum(i => i.SpentAmount));
        var totalRemaining = CompetenceExpenseHelper.RoundMoney(totalPlanned - totalSpent);
        var overallUsage = totalPlanned > 0m ? CompetenceExpenseHelper.RoundMoney((totalSpent / totalPlanned) * 100m) : 0m;

        return new MonthlyBudgetsResponse
        {
            Competence = targetCompetence,
            TotalPlanned = totalPlanned,
            TotalSpent = totalSpent,
            TotalRemaining = totalRemaining,
            OverallUsagePercent = overallUsage,
            NormalCount = items.Count(i => i.Status == BudgetStatus.Normal),
            WarningCount = items.Count(i => i.Status == BudgetStatus.Warning),
            ExceededCount = items.Count(i => i.Status == BudgetStatus.Exceeded),
            Items = items
        };
    }

    public async Task<CategoryBudgetItemResponse?> CreateBudgetAsync(
        string userId,
        CreateCategoryBudgetRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("Dados do orçamento são obrigatórios.");

        var competence = CompetenceExpenseHelper.ResolveCompetence(request.Competence);
        if (!MonthlySnapshotService.TryParseCompetence(competence, out var year, out var month))
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("Competência inválida! Use o formato YYYY-MM.");

        var threshold = request.WarningThresholdPercent ?? CategoryBudget.DefaultWarningThresholdPercent;
        if (!ValidateBudgetAmounts(request.PlannedAmount, threshold))
            return null;

        if (string.IsNullOrWhiteSpace(request.CategoryId))
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("A categoria é obrigatória.");

        var categoria = await _categoryValidator.ValidateAsync(request.CategoryId, userId, TransacaoType.Despesa, ct: ct);
        if (categoria is null || _notificador.TemNotificacao())
            return null;

        var existing = await ExecuteAsync(() =>
            _budgetRepository.GetByCategoryAndCompetenceAsync(userId, request.CategoryId, competence, asNoTracking: true, ct));

        if (existing is not null)
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("Já existe um orçamento cadastrado para esta categoria nesta competência.");

        var budget = CategoryBudget.Create(userId, request.CategoryId, competence, request.PlannedAmount, threshold);

        var saved = await ExecuteAsync(() => _budgetRepository.AddAsync(budget, ct));
        if (!saved || _notificador.TemNotificacao())
            return null;

        budget.Category = categoria;
        var spent = await GetSingleCategorySpentAsync(userId, year, month, budget.CategoryId, ct);

        return MapBudgetItem(budget, spent);
    }

    public async Task<CategoryBudgetItemResponse?> UpdateBudgetAsync(
        string userId,
        string budgetId,
        UpdateCategoryBudgetRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("Dados do orçamento são obrigatórios.");

        var budget = await ExecuteAsync(() =>
            _budgetRepository.GetByIdAsync(budgetId, userId, asNoTracking: false, includeCategoryDetails: true, ct));
        if (budget is null)
            return RetornaErroProcessamento<CategoryBudgetItemResponse>("Orçamento não encontrado.");

        var threshold = request.WarningThresholdPercent ?? budget.WarningThresholdPercent;
        if (!ValidateBudgetAmounts(request.PlannedAmount, threshold))
            return null;

        budget.UpdateBudget(request.PlannedAmount, threshold);

        var updated = await ExecuteAsync(() => _budgetRepository.UpdateAsync(budget, ct));
        if (!updated || _notificador.TemNotificacao())
            return null;

        MonthlySnapshotService.TryParseCompetence(budget.Competence, out var year, out var month);
        var spent = await GetSingleCategorySpentAsync(userId, year, month, budget.CategoryId, ct);

        return MapBudgetItem(budget, spent);
    }

    public async Task<bool> DeleteBudgetAsync(string userId, string budgetId, CancellationToken ct = default)
    {
        var budget = await ExecuteAsync(() =>
            _budgetRepository.GetByIdAsync(budgetId, userId, asNoTracking: false, includeCategoryDetails: false, ct));
        if (budget is null)
            return RetornaErroProcessamento<bool>("Orçamento não encontrado.");

        return await ExecuteAsync(() => _budgetRepository.DeleteAsync(budget, ct));
    }

    public async Task<CopyPreviousBudgetsResponse?> CopyFromPreviousMonthAsync(
        string userId,
        CopyPreviousBudgetsRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<CopyPreviousBudgetsResponse>("Dados da cópia são obrigatórios.");

        var targetCompetence = CompetenceExpenseHelper.ResolveCompetence(request.TargetCompetence);
        if (!MonthlySnapshotService.TryParseCompetence(targetCompetence, out var targetYear, out var targetMonth))
            return RetornaErroProcessamento<CopyPreviousBudgetsResponse>("Competência de destino inválida! Use o formato YYYY-MM.");

        var targetStart = new DateTime(targetYear, targetMonth, 1, 0, 0, 0, DateTimeKind.Utc);
        var sourceCompetence = Transacao.FormatCompetence(targetStart.AddMonths(-1));

        var sourceBudgets = await ExecuteAsync(() =>
            _budgetRepository.GetByCompetenceAsync(userId, sourceCompetence, asNoTracking: true, includeCategoryDetails: false, ct))
            ?? Array.Empty<CategoryBudget>();

        if (sourceBudgets.Count == 0)
            return RetornaErroProcessamento<CopyPreviousBudgetsResponse>($"Nenhum orçamento encontrado na competência anterior ({sourceCompetence}).");

        var copiedCount = 0;
        var overwrittenCount = 0;
        var skippedCount = 0;

        var success = await ExecuteAsync(() =>
            _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var existingTargets = await _budgetRepository.GetByCompetenceAsync(
                    userId, targetCompetence, asNoTracking: false, includeCategoryDetails: false, ct);
                var existingByCategory = existingTargets.ToDictionary(b => b.CategoryId, b => b);

                var toAdd = new List<CategoryBudget>();
                var toUpdate = new List<CategoryBudget>();

                foreach (var src in sourceBudgets)
                {
                    if (existingByCategory.TryGetValue(src.CategoryId, out var existing))
                    {
                        if (request.Overwrite)
                        {
                            existing.UpdateBudget(src.PlannedAmount, src.WarningThresholdPercent);
                            toUpdate.Add(existing);
                            overwrittenCount++;
                        }
                        else
                        {
                            skippedCount++;
                        }
                    }
                    else
                    {
                        toAdd.Add(CategoryBudget.Create(
                            userId,
                            src.CategoryId,
                            targetCompetence,
                            src.PlannedAmount,
                            src.WarningThresholdPercent));
                        copiedCount++;
                    }
                }

                if (toAdd.Count > 0)
                    await _budgetRepository.AddRangeAsync(toAdd, ct);

                if (toUpdate.Count > 0)
                    await _budgetRepository.UpdateRangeAsync(toUpdate, ct);

                return true;
            }, ct));

        if (!success || _notificador.TemNotificacao())
            return null;

        var updatedSummary = await GetMonthlyBudgetsAsync(userId, targetCompetence, ct);

        return new CopyPreviousBudgetsResponse
        {
            SourceCompetence = sourceCompetence,
            TargetCompetence = targetCompetence,
            CopiedCount = copiedCount,
            OverwrittenCount = overwrittenCount,
            SkippedCount = skippedCount,
            Items = updatedSummary?.Items ?? Array.Empty<CategoryBudgetItemResponse>()
        };
    }

    private bool ValidateBudgetAmounts(decimal plannedAmount, decimal threshold)
    {
        if (plannedAmount <= 0m)
        {
            RetornaErroProcessamento<CategoryBudgetItemResponse>("O valor planejado do orçamento deve ser maior que zero.");
            return false;
        }

        if (threshold <= 0m || threshold > 100m)
        {
            RetornaErroProcessamento<CategoryBudgetItemResponse>("O limiar de alerta deve estar entre 1% e 100%.");
            return false;
        }

        return true;
    }

    private async Task<decimal> GetSingleCategorySpentAsync(
        string userId,
        int year,
        int month,
        string categoryId,
        CancellationToken ct)
    {
        var spentMap = await GetNetExpenseByCategoryAsync(userId, year, month, categoryId, ct);
        return spentMap.TryGetValue(categoryId, out var spent) ? spent : 0m;
    }

    private async Task<Dictionary<string, decimal>> GetNetExpenseByCategoryAsync(
        string userId,
        int year,
        int month,
        string? categoryId,
        CancellationToken ct)
    {
        var (startUtc, endExclusiveUtc) = CompetenceExpenseHelper.GetCompetenceBoundsUtc(year, month);

        var txs = await ExecuteAsync(() =>
            _reportQueryRepository.GetTransactionsInPeriodAsync(
                userId,
                startUtc,
                endExclusiveUtc,
                AccountingRegime.Accrual,
                categoryId: categoryId,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        return CompetenceExpenseHelper.AggregateNetExpensesByCategory(txs);
    }

    private static CategoryBudgetItemResponse MapBudgetItem(CategoryBudget budget, decimal spentAmount)
    {
        var spent = Math.Max(0m, CompetenceExpenseHelper.RoundMoney(spentAmount));
        var remaining = CompetenceExpenseHelper.RoundMoney(budget.PlannedAmount - spent);
        var usagePercent = budget.CalculateUsagePercent(spent);
        var status = budget.EvaluateStatus(spent);

        return new CategoryBudgetItemResponse
        {
            Id = budget.Id,
            CategoryId = budget.CategoryId,
            CategoryName = budget.Category?.Name ?? "Categoria",
            CategoryIconUrl = budget.Category?.Icone?.Url,
            CategoryColorUrl = budget.Category?.Cor?.Url,
            AllocationBucket = budget.Category?.AllocationBucket,
            Competence = budget.Competence,
            PlannedAmount = budget.PlannedAmount,
            SpentAmount = spent,
            RemainingAmount = remaining,
            UsagePercent = usagePercent,
            WarningThresholdPercent = budget.WarningThresholdPercent,
            Status = status
        };
    }
}
