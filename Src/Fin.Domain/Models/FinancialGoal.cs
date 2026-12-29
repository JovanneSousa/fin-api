using Fin.Domain.Enums;
using Fin.Domain.Services;

namespace Fin.Domain.Models;

public class FinancialGoal : Entity
{
    public const int MaxNameLength = 100;
    public const int MaxNicknameLength = 60;
    public const int MaxDescriptionLength = 500;
    public const double PaceToleranceBand = 0.05d;

    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public string? NormalizedNickname { get; set; }
    public string? Description { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateTime StartDate { get; set; } = DateTime.UtcNow;
    public DateTime? TargetDate { get; set; }
    public GoalLinkType LinkType { get; set; } = GoalLinkType.Manual;
    public string? WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public string? WalletReserveId { get; set; }
    public WalletReserve? WalletReserve { get; set; }
    public string? CorId { get; set; }
    public Cor? Cor { get; set; }
    public string? IconId { get; set; }
    public Icon? Icon { get; set; }
    public GoalStatus Status { get; set; } = GoalStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<GoalContribution> Contributions { get; set; } = new List<GoalContribution>();

    public void UpdateNames(string name, string? nickname)
    {
        Name = name.Trim();
        NormalizedName = TextNormalizer.Normalize(Name);
        Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim();
        NormalizedNickname = Nickname is null ? null : TextNormalizer.Normalize(Nickname);
        UpdatedAt = DateTime.UtcNow;
    }

    public void ApplyContribution(decimal amount, GoalContributionType type)
    {
        if (LinkType != GoalLinkType.Manual)
            throw new InvalidOperationException("Aportes ou resgates manuais só são permitidos em metas sem vínculo automático.");

        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor da movimentação deve ser maior que zero.");

        if (type == GoalContributionType.Deposit)
        {
            CurrentAmount = decimal.Round(CurrentAmount + amount, 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            if (amount > CurrentAmount)
                throw new ArgumentOutOfRangeException(nameof(amount), "O valor do resgate não pode exceder o saldo atual da meta.");

            CurrentAmount = decimal.Round(CurrentAmount - amount, 2, MidpointRounding.AwayFromZero);
        }

        SyncCompletionStatus();
        UpdatedAt = DateTime.UtcNow;
    }

    public bool TryRevertContribution(decimal amount, GoalContributionType type)
    {
        if (LinkType != GoalLinkType.Manual || amount <= 0m)
            return false;

        var newBalance = type == GoalContributionType.Deposit
            ? decimal.Round(CurrentAmount - amount, 2, MidpointRounding.AwayFromZero)
            : decimal.Round(CurrentAmount + amount, 2, MidpointRounding.AwayFromZero);

        if (newBalance < 0m)
            return false;

        CurrentAmount = newBalance;
        SyncCompletionStatus();
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public void SyncCompletionStatus()
    {
        if (Status == GoalStatus.Archived)
            return;

        if (CurrentAmount >= TargetAmount && TargetAmount > 0m)
        {
            Status = GoalStatus.Completed;
        }
        else if (Status == GoalStatus.Completed && CurrentAmount < TargetAmount)
        {
            Status = GoalStatus.Active;
        }
    }

    public decimal CalculateProgressPercent(decimal effectiveCurrentAmount)
    {
        if (TargetAmount <= 0m || effectiveCurrentAmount <= 0m)
            return 0m;

        return decimal.Round(
            Math.Min(100m, (effectiveCurrentAmount / TargetAmount) * 100m),
            2,
            MidpointRounding.AwayFromZero);
    }

    public GoalPaceStatus EvaluatePace(decimal effectiveCurrentAmount, DateTime referenceDateUtc)
    {
        if (TargetAmount > 0m && effectiveCurrentAmount >= TargetAmount)
            return GoalPaceStatus.Completed;

        if (!TargetDate.HasValue)
            return GoalPaceStatus.OnTrack;

        var refDate = referenceDateUtc.Date;
        var targetDate = TargetDate.Value.Date;
        var startDate = StartDate.Date;

        if (refDate > targetDate)
            return GoalPaceStatus.Overdue;

        var totalDays = (targetDate - startDate).TotalDays;
        if (totalDays <= 0d || refDate <= startDate)
            return GoalPaceStatus.OnTrack;

        var elapsedDays = (refDate - startDate).TotalDays;
        var expectedProgress = Math.Clamp(elapsedDays / totalDays, 0d, 1d);
        var actualProgress = TargetAmount > 0m
            ? (double)Math.Clamp(effectiveCurrentAmount / TargetAmount, 0m, 1m)
            : 0d;

        var delta = actualProgress - expectedProgress;
        if (delta > PaceToleranceBand)
            return GoalPaceStatus.Ahead;

        if (delta < -PaceToleranceBand)
            return GoalPaceStatus.Behind;

        return GoalPaceStatus.OnTrack;
    }

    public decimal? CalculateSuggestedMonthlyContribution(decimal effectiveCurrentAmount, DateTime referenceDateUtc)
    {
        if (!TargetDate.HasValue)
            return null;

        var remaining = Math.Max(0m, decimal.Round(TargetAmount - effectiveCurrentAmount, 2, MidpointRounding.AwayFromZero));
        if (remaining == 0m)
            return 0m;

        var refDate = referenceDateUtc.Date;
        var targetDate = TargetDate.Value.Date;

        if (refDate >= targetDate)
            return remaining;

        var remainingDays = (targetDate - refDate).TotalDays;
        var remainingMonths = Math.Max(1m, (decimal)(remainingDays / 30.4375d));

        return decimal.Round(remaining / remainingMonths, 2, MidpointRounding.AwayFromZero);
    }
}
