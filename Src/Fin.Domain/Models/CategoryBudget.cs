using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class CategoryBudget : Entity
{
    public const decimal DefaultWarningThresholdPercent = 80m;

    public string UserId { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public Categoria? Category { get; set; }
    public string Competence { get; set; } = string.Empty;
    public decimal PlannedAmount { get; set; }
    public decimal WarningThresholdPercent { get; set; } = DefaultWarningThresholdPercent;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public static CategoryBudget Create(
        string userId,
        string categoryId,
        string competence,
        decimal plannedAmount,
        decimal warningThresholdPercent = DefaultWarningThresholdPercent)
    {
        var now = DateTime.UtcNow;
        var budget = new CategoryBudget
        {
            UserId = userId,
            CategoryId = categoryId,
            Competence = competence,
            CreatedAt = now,
            UpdatedAt = now
        };
        budget.UpdateBudget(plannedAmount, warningThresholdPercent);
        return budget;
    }

    public decimal CalculateUsagePercent(decimal spentAmount)
    {
        if (PlannedAmount <= 0m || spentAmount <= 0m)
            return 0m;

        return decimal.Round((spentAmount / PlannedAmount) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public BudgetStatus EvaluateStatus(decimal spentAmount)
    {
        if (spentAmount > PlannedAmount)
            return BudgetStatus.Exceeded;

        var usagePercent = CalculateUsagePercent(spentAmount);
        if (usagePercent >= WarningThresholdPercent)
            return BudgetStatus.Warning;

        return BudgetStatus.Normal;
    }

    public static string? ValidateBudgetAmounts(decimal plannedAmount, decimal warningThresholdPercent)
    {
        if (plannedAmount <= 0m)
            return "O valor planejado do orçamento deve ser maior que zero.";

        if (warningThresholdPercent <= 0m || warningThresholdPercent > 100m)
            return "O limiar de alerta deve estar entre 1% e 100%.";

        return null;
    }

    public void UpdateBudget(decimal plannedAmount, decimal warningThresholdPercent)
    {
        var validationError = ValidateBudgetAmounts(plannedAmount, warningThresholdPercent);
        if (validationError is not null)
        {
            var paramName = plannedAmount <= 0m ? nameof(plannedAmount) : nameof(warningThresholdPercent);
            throw new ArgumentOutOfRangeException(paramName, validationError);
        }

        PlannedAmount = decimal.Round(plannedAmount, 2, MidpointRounding.AwayFromZero);
        WarningThresholdPercent = decimal.Round(warningThresholdPercent, 2, MidpointRounding.AwayFromZero);
        UpdatedAt = DateTime.UtcNow;
    }
}
