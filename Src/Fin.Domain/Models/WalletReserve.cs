using Fin.Domain.Services;

namespace Fin.Domain.Models;

public class WalletReserve : Entity
{
    public const int MaxNameLength = 100;

    public string UserId { get; set; } = string.Empty;
    public string WalletId { get; set; } = string.Empty;
    public Wallet? Wallet { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public decimal? TargetAmount { get; set; }
    public string? CorId { get; set; }
    public Cor? Cor { get; set; }
    public string? IconId { get; set; }
    public Icon? Icon { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void UpdateDetails(string name, decimal? targetAmount, string? corId, string? iconId)
    {
        Name = name.Trim();
        NormalizedName = TextNormalizer.Normalize(Name);
        TargetAmount = targetAmount;
        CorId = string.IsNullOrWhiteSpace(corId) ? null : corId.Trim();
        IconId = string.IsNullOrWhiteSpace(iconId) ? null : iconId.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void Allocate(decimal amount)
    {
        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor de alocação deve ser maior que zero.");

        CurrentAmount = decimal.Round(CurrentAmount + amount, 2, MidpointRounding.AwayFromZero);
        UpdatedAt = DateTime.UtcNow;
    }

    public void Redeem(decimal amount)
    {
        if (amount <= 0m || amount > CurrentAmount)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor de resgate deve estar entre 0,01 e o saldo atual da caixinha.");

        CurrentAmount = decimal.Round(CurrentAmount - amount, 2, MidpointRounding.AwayFromZero);
        UpdatedAt = DateTime.UtcNow;
    }

    public decimal? CalculateProgressPercentage()
    {
        if (!TargetAmount.HasValue || TargetAmount.Value <= 0m)
            return null;

        return decimal.Round(Math.Min(100m, (CurrentAmount / TargetAmount.Value) * 100m), 2, MidpointRounding.AwayFromZero);
    }
}
