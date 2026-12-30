using Fin.Domain.Enums;
using Fin.Domain.Services;

namespace Fin.Domain.Models;

public class Wallet : Entity
{
    public const string DefaultWalletName = "Carteira Principal";
    public const int MaxNameLength = 100;
    public const int MaxNicknameLength = 60;

    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public string? NormalizedNickname { get; set; }
    public WalletType Type { get; set; } = WalletType.Checking;
    public decimal InitialBalance { get; set; }
    public string? CorId { get; set; }
    public Cor? Cor { get; set; }
    public string? IconId { get; set; }
    public Icon? Icon { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Transacao> Transactions { get; set; } = new List<Transacao>();
    public ICollection<WalletReserve> Reserves { get; set; } = new List<WalletReserve>();

    public static Wallet CreateDefault(string userId)
    {
        var now = DateTime.UtcNow;
        return new Wallet
        {
            UserId = userId,
            Name = DefaultWalletName,
            NormalizedName = TextNormalizer.Normalize(DefaultWalletName),
            Nickname = "Principal",
            NormalizedNickname = TextNormalizer.Normalize("Principal"),
            Type = WalletType.Checking,
            InitialBalance = 0m,
            IsDefault = true,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void UpdateNames(string name, string? nickname)
    {
        Name = name.Trim();
        NormalizedName = TextNormalizer.Normalize(Name);
        Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim();
        NormalizedNickname = Nickname is null ? null : TextNormalizer.Normalize(Nickname);
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetAsDefault()
    {
        IsDefault = true;
        IsActive = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void UnsetDefault()
    {
        IsDefault = false;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool IsSavingsAccount()
        => Type == WalletType.Savings || Type == WalletType.Investment;

    public void Archive()
    {
        IsActive = false;
        IsDefault = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
