using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class AllocationRuleService : BaseService, IAllocationRuleService
{
    private readonly IAllocationRuleRepository _allocationRuleRepository;
    private readonly IReportQueryRepository _reportQueryRepository;
    private readonly ICategoriaRepository _categoriaRepository;

    public AllocationRuleService(
        IAllocationRuleRepository allocationRuleRepository,
        IReportQueryRepository reportQueryRepository,
        ICategoriaRepository categoriaRepository,
        INotificador notificador,
        ILogger<AllocationRuleService>? logger = null)
        : base(notificador, logger)
    {
        _allocationRuleRepository = allocationRuleRepository;
        _reportQueryRepository = reportQueryRepository;
        _categoriaRepository = categoriaRepository;
    }

    public async Task<AllocationRuleResponse?> GetAllocationRuleAsync(string userId, CancellationToken ct = default)
    {
        var rule = await ExecuteAsync(() => _allocationRuleRepository.GetByUserIdAsync(userId, asNoTracking: true, ct));
        if (_notificador.TemNotificacao())
            return null;

        return MapAllocationRule(rule);
    }

    public async Task<AllocationRuleResponse?> UpsertAllocationRuleAsync(
        string userId,
        UpsertAllocationRuleRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            return RetornaErroProcessamento<AllocationRuleResponse>("Dados da regra de alocação são obrigatórios.");

        var candidate = AllocationRule.CreateDefault(userId);
        candidate.UpdateRule(request.EssentialPercent, request.WantPercent, request.SavingsPercent, request.MonthlyIncomeTarget);

        var validationError = AllocationRule.ValidateAllocation(
            candidate.EssentialPercent,
            candidate.WantPercent,
            candidate.SavingsPercent,
            candidate.MonthlyIncomeTarget);
        if (validationError is not null)
            return RetornaErroProcessamento<AllocationRuleResponse>(validationError);

        var existing = await ExecuteAsync(() => _allocationRuleRepository.GetByUserIdAsync(userId, asNoTracking: false, ct));
        if (_notificador.TemNotificacao())
            return null;

        if (existing is null)
        {
            var added = await ExecuteAsync(() => _allocationRuleRepository.AddAsync(candidate, ct));
            if (!added || _notificador.TemNotificacao())
                return null;

            return MapAllocationRule(candidate);
        }

        existing.UpdateRule(request.EssentialPercent, request.WantPercent, request.SavingsPercent, request.MonthlyIncomeTarget);
        var updated = await ExecuteAsync(() => _allocationRuleRepository.UpdateAsync(existing, ct));
        if (!updated || _notificador.TemNotificacao())
            return null;

        return MapAllocationRule(existing);
    }

    public async Task<AllocationSummaryResponse?> GetAllocationSummaryAsync(
        string userId,
        string? competence = null,
        CancellationToken ct = default)
    {
        var targetCompetence = CompetenceExpenseHelper.ResolveCompetence(competence);
        if (!MonthlySnapshotService.TryParseCompetence(targetCompetence, out var year, out var month))
            return RetornaErroProcessamento<AllocationSummaryResponse>("Competência inválida! Use o formato YYYY-MM.");

        var ruleEntity = await ExecuteAsync(() => _allocationRuleRepository.GetByUserIdAsync(userId, asNoTracking: true, ct));
        var ruleDto = MapAllocationRule(ruleEntity);

        var (startUtc, endExclusiveUtc) = CompetenceExpenseHelper.GetCompetenceBoundsUtc(year, month);

        var txs = await ExecuteAsync(() =>
            _reportQueryRepository.GetTransactionsInPeriodAsync(userId, startUtc, endExclusiveUtc, AccountingRegime.Accrual, ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var categories = (await ExecuteAsync(() => _categoriaRepository.GetAllAsync(userId)))?.ToList()
            ?? new List<CategoriaDTO>();
        var categoryMap = categories.ToDictionary(c => c.Id, c => c);

        var totalIncome = CompetenceExpenseHelper.RoundMoney(txs
            .Where(t => t.Type == TransacaoType.Renda && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor));

        var spentByCategory = CompetenceExpenseHelper.AggregateNetExpensesByCategory(txs);
        var totalExpense = CompetenceExpenseHelper.RoundMoney(spentByCategory.Values.Sum());

        var (essentialRealized, wantRealized, savingsCategoryRealized, unclassifiedTotal, unclassifiedCategories) =
            GroupExpensesByBucket(spentByCategory, categoryMap);

        // Poupança realizada = categorias marcadas como Savings
        //   + transferências líquidas de contas comuns para contas Poupança/Investimentos
        //   + aportes líquidos em Caixinhas de contas comuns (sem dupla contagem)
        // Com piso em R$ 0,00 (resgates abatem aportes do mês, sem exibir poupança negativa).
        var netSavingsTransfers = await ExecuteAsync(() =>
            _reportQueryRepository.GetNetSavingsTransfersInPeriodAsync(userId, startUtc, endExclusiveUtc, ct));
        var netReserveContributions = await ExecuteAsync(() =>
            _reportQueryRepository.GetNetNonSavingsReserveMovementsInCompetenceAsync(userId, targetCompetence, ct));

        var netAccountSavings = CompetenceExpenseHelper.RoundMoney(netSavingsTransfers + netReserveContributions);
        var savingsRealized = Math.Max(0m, CompetenceExpenseHelper.RoundMoney(savingsCategoryRealized + netAccountSavings));
        var unallocatedAmount = Math.Max(
            0m,
            CompetenceExpenseHelper.RoundMoney(totalIncome - totalExpense - Math.Max(0m, netAccountSavings)));

        var (incomeBase, incomeBaseSource) = ResolveIncomeBase(totalIncome, ruleDto.MonthlyIncomeTarget);

        var buckets = new List<AllocationBucketSummaryDto>
        {
            BuildBucketSummary(AllocationBucket.Essential, "Essenciais", ruleDto.EssentialPercent, essentialRealized, incomeBase, isSavings: false),
            BuildBucketSummary(AllocationBucket.Want, "Desejos", ruleDto.WantPercent, wantRealized, incomeBase, isSavings: false),
            BuildBucketSummary(AllocationBucket.Savings, "Poupança e Investimentos", ruleDto.SavingsPercent, savingsRealized, incomeBase, isSavings: true)
        };

        var unclassifiedPercent = incomeBase > 0m
            ? CompetenceExpenseHelper.RoundMoney((unclassifiedTotal / incomeBase) * 100m)
            : 0m;

        var unallocatedPercent = incomeBase > 0m
            ? CompetenceExpenseHelper.RoundMoney((unallocatedAmount / incomeBase) * 100m)
            : 0m;

        return new AllocationSummaryResponse
        {
            Competence = targetCompetence,
            Rule = ruleDto,
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            IncomeBase = incomeBase,
            IncomeBaseSource = incomeBaseSource,
            Buckets = buckets,
            UnclassifiedAmount = unclassifiedTotal,
            UnclassifiedPercentOfIncome = unclassifiedPercent,
            UnallocatedAmount = unallocatedAmount,
            UnallocatedPercentOfIncome = unallocatedPercent,
            UnclassifiedCategories = unclassifiedCategories.OrderByDescending(c => c.Amount).ToList()
        };
    }

    private static (decimal Essential, decimal Want, decimal SavingsCategory, decimal Unclassified, List<UnclassifiedCategoryExpenseDto> UnclassifiedCategories)
        GroupExpensesByBucket(Dictionary<string, decimal> spentByCategory, Dictionary<string, CategoriaDTO> categoryMap)
    {
        decimal essential = 0m;
        decimal want = 0m;
        decimal savingsCategory = 0m;
        decimal unclassified = 0m;
        var unclassifiedCategories = new List<UnclassifiedCategoryExpenseDto>();

        foreach (var (categoryId, amount) in spentByCategory)
        {
            if (amount <= 0m)
                continue;

            categoryMap.TryGetValue(categoryId, out var cat);
            switch (cat?.AllocationBucket)
            {
                case AllocationBucket.Essential:
                    essential += amount;
                    break;
                case AllocationBucket.Want:
                    want += amount;
                    break;
                case AllocationBucket.Savings:
                    savingsCategory += amount;
                    break;
                default:
                    unclassified += amount;
                    unclassifiedCategories.Add(new UnclassifiedCategoryExpenseDto
                    {
                        CategoryId = categoryId,
                        CategoryName = cat?.Name ?? "Sem categoria",
                        Amount = CompetenceExpenseHelper.RoundMoney(amount)
                    });
                    break;
            }
        }

        return (
            CompetenceExpenseHelper.RoundMoney(essential),
            CompetenceExpenseHelper.RoundMoney(want),
            CompetenceExpenseHelper.RoundMoney(savingsCategory),
            CompetenceExpenseHelper.RoundMoney(unclassified),
            unclassifiedCategories
        );
    }

    private static (decimal IncomeBase, string Source) ResolveIncomeBase(decimal totalIncome, decimal? monthlyIncomeTarget)
    {
        if (totalIncome > 0m)
            return (totalIncome, "Actual");

        if (monthlyIncomeTarget.HasValue && monthlyIncomeTarget.Value > 0m)
            return (monthlyIncomeTarget.Value, "Target");

        return (0m, "None");
    }

    private static AllocationRuleResponse MapAllocationRule(AllocationRule? rule)
    {
        if (rule is null)
        {
            return new AllocationRuleResponse
            {
                Id = null,
                EssentialPercent = AllocationRule.DefaultEssentialPercent,
                WantPercent = AllocationRule.DefaultWantPercent,
                SavingsPercent = AllocationRule.DefaultSavingsPercent,
                MonthlyIncomeTarget = null,
                IsCustomized = false,
                UpdatedAt = null
            };
        }

        return new AllocationRuleResponse
        {
            Id = rule.Id,
            EssentialPercent = rule.EssentialPercent,
            WantPercent = rule.WantPercent,
            SavingsPercent = rule.SavingsPercent,
            MonthlyIncomeTarget = rule.MonthlyIncomeTarget,
            IsCustomized = true,
            UpdatedAt = rule.UpdatedAt
        };
    }

    private static AllocationBucketSummaryDto BuildBucketSummary(
        AllocationBucket bucket,
        string label,
        decimal targetPercent,
        decimal realizedAmount,
        decimal incomeBase,
        bool isSavings)
    {
        var plannedAmount = incomeBase > 0m
            ? CompetenceExpenseHelper.RoundMoney(incomeBase * (targetPercent / 100m))
            : 0m;

        var realizedPercent = incomeBase > 0m
            ? CompetenceExpenseHelper.RoundMoney((realizedAmount / incomeBase) * 100m)
            : 0m;

        var varianceAmount = CompetenceExpenseHelper.RoundMoney(realizedAmount - plannedAmount);
        var variancePercent = CompetenceExpenseHelper.RoundMoney(realizedPercent - targetPercent);

        var status = incomeBase <= 0m
            ? "NoIncomeBase"
            : isSavings
                ? (realizedAmount >= plannedAmount ? "OnTarget" : "BelowTarget")
                : (realizedAmount > plannedAmount ? "OverBudget" : "OnTarget");

        return new AllocationBucketSummaryDto
        {
            Bucket = bucket,
            Label = label,
            TargetPercent = targetPercent,
            PlannedAmount = plannedAmount,
            RealizedAmount = realizedAmount,
            RealizedPercentOfIncome = realizedPercent,
            VarianceAmount = varianceAmount,
            VariancePercent = variancePercent,
            Status = status
        };
    }
}
