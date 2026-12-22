using Fin.Domain.Enums;
using Fin.Domain.Services;
using Fin.Domain.ValueObjects;

namespace Fin.Domain.Models;

public class CreditCard : Entity
{
    public const int MaxNameLength = 100;
    public const int MaxNicknameLength = 60;

    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public string? NormalizedNickname { get; set; }
    public CardBrand Brand { get; set; } = CardBrand.Mastercard;
    public string? LastFourDigits { get; set; }
    public decimal CreditLimit { get; set; }
    public int ClosingDay { get; set; } = 10;
    public int DueDay { get; set; } = 17;
    public string DefaultWalletId { get; set; } = string.Empty;
    public Wallet? DefaultWallet { get; set; }
    public string? CorId { get; set; }
    public Cor? Cor { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();

    public int GetBestPurchaseDay()
        => BillingCycle.CalculateBestPurchaseDay(ClosingDay);

    public decimal CalculateAvailableLimit(decimal committedLimit)
        => Math.Max(0m, CreditLimit - committedLimit);

    public void UpdateNames(string name, string? nickname)
    {
        Name = name.Trim();
        NormalizedName = TextNormalizer.Normalize(Name);
        Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim();
        NormalizedNickname = Nickname is null ? null : TextNormalizer.Normalize(Nickname);
        UpdatedAt = DateTime.UtcNow;
    }

    public void Archive()
    {
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
