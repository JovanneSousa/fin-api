namespace Fin.Domain.Models;

public class AllocationRule : Entity
{
    public const decimal DefaultEssentialPercent = 50m;
    public const decimal DefaultWantPercent = 30m;
    public const decimal DefaultSavingsPercent = 20m;

    public string UserId { get; set; } = string.Empty;
    public decimal EssentialPercent { get; set; } = DefaultEssentialPercent;
    public decimal WantPercent { get; set; } = DefaultWantPercent;
    public decimal SavingsPercent { get; set; } = DefaultSavingsPercent;
    public decimal? MonthlyIncomeTarget { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public static AllocationRule CreateDefault(string userId)
    {
        var now = DateTime.UtcNow;
        return new AllocationRule
        {
            UserId = userId,
            EssentialPercent = DefaultEssentialPercent,
            WantPercent = DefaultWantPercent,
            SavingsPercent = DefaultSavingsPercent,
            MonthlyIncomeTarget = null,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public bool IsValidAllocation()
    {
        if (EssentialPercent < 0m || WantPercent < 0m || SavingsPercent < 0m)
            return false;

        if (MonthlyIncomeTarget.HasValue && MonthlyIncomeTarget.Value < 0m)
            return false;

        var total = decimal.Round(EssentialPercent + WantPercent + SavingsPercent, 2, MidpointRounding.AwayFromZero);
        return total == 100m;
    }

    public void UpdateRule(decimal essentialPercent, decimal wantPercent, decimal savingsPercent, decimal? monthlyIncomeTarget)
    {
        EssentialPercent = decimal.Round(essentialPercent, 2, MidpointRounding.AwayFromZero);
        WantPercent = decimal.Round(wantPercent, 2, MidpointRounding.AwayFromZero);
        SavingsPercent = decimal.Round(savingsPercent, 2, MidpointRounding.AwayFromZero);
        MonthlyIncomeTarget = monthlyIncomeTarget.HasValue
            ? decimal.Round(monthlyIncomeTarget.Value, 2, MidpointRounding.AwayFromZero)
            : null;
        UpdatedAt = DateTime.UtcNow;
    }
}
