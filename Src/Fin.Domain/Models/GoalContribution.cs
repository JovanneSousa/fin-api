using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class GoalContribution : Entity
{
    public const int MaxNotesLength = 255;

    public string GoalId { get; set; } = string.Empty;
    public FinancialGoal? Goal { get; set; }
    public string UserId { get; set; } = string.Empty;
    public GoalContributionType Type { get; set; } = GoalContributionType.Deposit;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
