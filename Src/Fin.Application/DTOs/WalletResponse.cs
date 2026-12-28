using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.DTOs;

public class WalletReserveResponse
{
    public string Id { get; set; } = string.Empty;
    public string WalletId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public decimal? TargetAmount { get; set; }
    public decimal? ProgressPercentage { get; set; }
    public string? CorId { get; set; }
    public string? ColorHex { get; set; }
    public string? IconId { get; set; }
    public string? IconName { get; set; }
    public bool IsActive { get; set; }
}

public class WalletResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public WalletType Type { get; set; }
    public decimal InitialBalance { get; set; }
    public decimal RealBalance { get; set; }
    public decimal ReservedBalance { get; set; }
    public decimal AvailableBalance { get; set; }
    public decimal ProjectedBalance { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public string? CorId { get; set; }
    public string? ColorHex { get; set; }
    public string? IconId { get; set; }
    public string? IconName { get; set; }
    public IReadOnlyList<WalletReserveResponse> Reserves { get; set; } = Array.Empty<WalletReserveResponse>();
}

public record CreateWalletRequest
{
    [Required]
    [StringLength(Wallet.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(Wallet.MaxNicknameLength)]
    public string? Nickname { get; set; }

    public WalletType Type { get; set; } = WalletType.Checking;
    public decimal InitialBalance { get; set; } = 0m;
    public string? CorId { get; set; }
    public string? IconId { get; set; }
}

public record UpdateWalletRequest
{
    [Required]
    [StringLength(Wallet.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(Wallet.MaxNicknameLength)]
    public string? Nickname { get; set; }

    public WalletType Type { get; set; } = WalletType.Checking;
    public string? CorId { get; set; }
    public string? IconId { get; set; }
}

public record TransferBetweenWalletsRequest
{
    [Required]
    public string SourceWalletId { get; set; } = string.Empty;

    [Required]
    public string DestinationWalletId { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    public DateTime? Date { get; set; }

    [StringLength(200)]
    public string? Description { get; set; }

    [StringLength(128)]
    public string? IdempotencyKey { get; set; }
}

public class TransferBetweenWalletsResponse
{
    public string DebitTransactionId { get; set; } = string.Empty;
    public string CreditTransactionId { get; set; } = string.Empty;
    public WalletResponse SourceWallet { get; set; } = new();
    public WalletResponse DestinationWallet { get; set; } = new();
}

public record AdjustWalletBalanceRequest
{
    public decimal TargetRealBalance { get; set; }
    public DateTime? Date { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }

    [StringLength(128)]
    public string? IdempotencyKey { get; set; }
}

public class AdjustWalletBalanceResponse
{
    public string? AdjustmentTransactionId { get; set; }
    public decimal Delta { get; set; }
    public WalletResponse Wallet { get; set; } = new();
}

public record CreateWalletReserveRequest
{
    [Required]
    [StringLength(WalletReserve.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue)]
    public decimal? TargetAmount { get; set; }

    [Range(0, double.MaxValue)]
    public decimal InitialAmount { get; set; } = 0m;

    public string? CorId { get; set; }
    public string? IconId { get; set; }
}

public record UpdateWalletReserveRequest
{
    [Required]
    [StringLength(WalletReserve.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue)]
    public decimal? TargetAmount { get; set; }

    public string? CorId { get; set; }
    public string? IconId { get; set; }
}

public record WalletReserveMovementRequest
{
    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }
}
