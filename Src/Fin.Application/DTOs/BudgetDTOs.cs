using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public record CreateCategoryBudgetRequest
{
    public string CategoryId { get; init; } = string.Empty;
    public string Competence { get; init; } = string.Empty;
    public decimal PlannedAmount { get; init; }
    public decimal? WarningThresholdPercent { get; init; }
}

public record UpdateCategoryBudgetRequest
{
    public decimal PlannedAmount { get; init; }
    public decimal? WarningThresholdPercent { get; init; }
}

public record CopyPreviousBudgetsRequest
{
    public string TargetCompetence { get; init; } = string.Empty;
    public bool Overwrite { get; init; } = false;
}

public record CategoryBudgetItemResponse
{
    public string Id { get; init; } = string.Empty;
    public string CategoryId { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? CategoryIconUrl { get; init; }
    public string? CategoryColorUrl { get; init; }
    public AllocationBucket? AllocationBucket { get; init; }
    public string Competence { get; init; } = string.Empty;
    public decimal PlannedAmount { get; init; }
    public decimal SpentAmount { get; init; }
    public decimal RemainingAmount { get; init; }
    public decimal UsagePercent { get; init; }
    public decimal WarningThresholdPercent { get; init; }
    public BudgetStatus Status { get; init; }
}

public record MonthlyBudgetsResponse
{
    public string Competence { get; init; } = string.Empty;
    public decimal TotalPlanned { get; init; }
    public decimal TotalSpent { get; init; }
    public decimal TotalRemaining { get; init; }
    public decimal OverallUsagePercent { get; init; }
    public int NormalCount { get; init; }
    public int WarningCount { get; init; }
    public int ExceededCount { get; init; }
    public IReadOnlyList<CategoryBudgetItemResponse> Items { get; init; } = Array.Empty<CategoryBudgetItemResponse>();
}

public record CopyPreviousBudgetsResponse
{
    public string SourceCompetence { get; init; } = string.Empty;
    public string TargetCompetence { get; init; } = string.Empty;
    public int CopiedCount { get; init; }
    public int OverwrittenCount { get; init; }
    public int SkippedCount { get; init; }
    public IReadOnlyList<CategoryBudgetItemResponse> Items { get; init; } = Array.Empty<CategoryBudgetItemResponse>();
    public MonthlyBudgetsResponse? Summary { get; init; }
}

public record UpsertAllocationRuleRequest
{
    public decimal EssentialPercent { get; init; }
    public decimal WantPercent { get; init; }
    public decimal SavingsPercent { get; init; }
    public decimal? MonthlyIncomeTarget { get; init; }
}

public record AllocationRuleResponse
{
    public string? Id { get; init; }
    public decimal EssentialPercent { get; init; }
    public decimal WantPercent { get; init; }
    public decimal SavingsPercent { get; init; }
    public decimal? MonthlyIncomeTarget { get; init; }
    public bool IsCustomized { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

public record AllocationBucketSummaryDto
{
    public AllocationBucket Bucket { get; init; }
    public string Label { get; init; } = string.Empty;
    public decimal TargetPercent { get; init; }
    public decimal PlannedAmount { get; init; }
    public decimal RealizedAmount { get; init; }
    public decimal RealizedPercentOfIncome { get; init; }
    public decimal VarianceAmount { get; init; }
    public decimal VariancePercent { get; init; }
    public string Status { get; init; } = "OnTarget";
}

public record UnclassifiedCategoryExpenseDto
{
    public string CategoryId { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

public record AllocationSummaryResponse
{
    public string Competence { get; init; } = string.Empty;
    public AllocationRuleResponse Rule { get; init; } = new();
    public decimal TotalIncome { get; init; }
    public decimal TotalExpense { get; init; }
    public decimal IncomeBase { get; init; }
    public string IncomeBaseSource { get; init; } = "None";
    public IReadOnlyList<AllocationBucketSummaryDto> Buckets { get; init; } = Array.Empty<AllocationBucketSummaryDto>();
    public decimal UnclassifiedAmount { get; init; }
    public decimal UnclassifiedPercentOfIncome { get; init; }
    public decimal UnallocatedAmount { get; init; }
    public decimal UnallocatedPercentOfIncome { get; init; }
    public IReadOnlyList<UnclassifiedCategoryExpenseDto> UnclassifiedCategories { get; init; } = Array.Empty<UnclassifiedCategoryExpenseDto>();
}
