using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public record CreateFinancialGoalRequest
{
    public string Name { get; init; } = string.Empty;
    public string? Nickname { get; init; }
    public string? Description { get; init; }
    public decimal TargetAmount { get; init; }
    public decimal InitialAmount { get; init; } = 0m;
    public DateTime? StartDate { get; init; }
    public DateTime? TargetDate { get; init; }
    public GoalLinkType LinkType { get; init; } = GoalLinkType.Manual;
    public string? WalletId { get; init; }
    public string? WalletReserveId { get; init; }
    public string? CorId { get; init; }
    public string? IconId { get; init; }
}

public record UpdateFinancialGoalRequest
{
    public string Name { get; init; } = string.Empty;
    public string? Nickname { get; init; }
    public string? Description { get; init; }
    public decimal TargetAmount { get; init; }
    public DateTime? StartDate { get; init; }
    public DateTime? TargetDate { get; init; }
    public GoalLinkType LinkType { get; init; } = GoalLinkType.Manual;
    public string? WalletId { get; init; }
    public string? WalletReserveId { get; init; }
    public string? CorId { get; init; }
    public string? IconId { get; init; }
    public GoalStatus? Status { get; init; }
}

public record GoalContributionRequest
{
    public decimal Amount { get; init; }
    public DateTime? Date { get; init; }
    public string? Notes { get; init; }
}

public record GoalContributionDto
{
    public string Id { get; init; } = string.Empty;
    public string GoalId { get; init; } = string.Empty;
    public GoalContributionType Type { get; init; }
    public decimal Amount { get; init; }
    public DateTime Date { get; init; }
    public string? Notes { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record FinancialGoalResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Nickname { get; init; }
    public string? Description { get; init; }
    public decimal TargetAmount { get; init; }
    public decimal CurrentAmount { get; init; }
    public decimal RemainingAmount { get; init; }
    public decimal ProgressPercent { get; init; }
    public DateTime StartDate { get; init; }
    public DateTime? TargetDate { get; init; }
    public int? RemainingDays { get; init; }
    public decimal? SuggestedMonthlyContribution { get; init; }
    public GoalPaceStatus PaceStatus { get; init; }
    public GoalLinkType LinkType { get; init; }
    public string? WalletId { get; init; }
    public string? WalletName { get; init; }
    public string? WalletReserveId { get; init; }
    public string? WalletReserveName { get; init; }
    public string? CorId { get; init; }
    public string? CorUrl { get; init; }
    public string? IconId { get; init; }
    public string? IconUrl { get; init; }
    public GoalStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public IReadOnlyList<GoalContributionDto>? Contributions { get; init; }
}

public record FinancialGoalsSummaryResponse
{
    public int TotalGoals { get; init; }
    public int ActiveCount { get; init; }
    public int CompletedCount { get; init; }
    public int OverdueCount { get; init; }
    public decimal TotalTargetAmount { get; init; }
    public decimal TotalCurrentAmount { get; init; }
    public decimal OverallProgressPercent { get; init; }
    public IReadOnlyList<FinancialGoalResponse> Items { get; init; } = Array.Empty<FinancialGoalResponse>();
}
