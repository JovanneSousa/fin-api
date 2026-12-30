using Fin.Domain.Enums;

namespace Fin.Domain.Models;

public class WalletReserveMovement : Entity
{
    public string UserId { get; set; } = string.Empty;
    public string WalletId { get; set; } = string.Empty;
    public Wallet? Wallet { get; set; }
    public string WalletReserveId { get; set; } = string.Empty;
    public WalletReserve? WalletReserve { get; set; }
    public ReserveMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public string Competence { get; set; } = string.Empty;

    public static WalletReserveMovement Create(
        string userId,
        string walletId,
        string walletReserveId,
        ReserveMovementType type,
        decimal amount,
        DateTime? occurredAtUtc = null)
    {
        if (amount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor da movimentação da caixinha deve ser maior que zero.");

        var timestamp = occurredAtUtc.HasValue && occurredAtUtc.Value != default
            ? (occurredAtUtc.Value.Kind == DateTimeKind.Utc
                ? occurredAtUtc.Value
                : DateTime.SpecifyKind(occurredAtUtc.Value, DateTimeKind.Utc))
            : DateTime.UtcNow;

        return new WalletReserveMovement
        {
            UserId = userId,
            WalletId = walletId,
            WalletReserveId = walletReserveId,
            Type = type,
            Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            OccurredAt = timestamp,
            Competence = Transacao.FormatCompetence(timestamp)
        };
    }
}
