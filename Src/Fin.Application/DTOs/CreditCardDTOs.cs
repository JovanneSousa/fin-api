using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.DTOs;

public class CreditCardResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public CardBrand Brand { get; set; }
    public string? LastFourDigits { get; set; }
    public decimal CreditLimit { get; set; }
    public decimal CommittedLimit { get; set; }
    public decimal AvailableLimit { get; set; }
    public int ClosingDay { get; set; }
    public int DueDay { get; set; }
    public int BestPurchaseDay { get; set; }
    public string DefaultWalletId { get; set; } = string.Empty;
    public string? DefaultWalletName { get; set; }
    public string? CorId { get; set; }
    public string? ColorHex { get; set; }
    public bool IsActive { get; set; }
    public string? CurrentInvoiceId { get; set; }
    public string? CurrentInvoiceCompetence { get; set; }
    public decimal CurrentInvoiceAmount { get; set; }
}

public record CreateCreditCardRequest
{
    [Required]
    [StringLength(CreditCard.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(CreditCard.MaxNicknameLength)]
    public string? Nickname { get; set; }

    public CardBrand Brand { get; set; } = CardBrand.Mastercard;

    [StringLength(4, MinimumLength = 4)]
    public string? LastFourDigits { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal CreditLimit { get; set; }

    [Range(1, 31)]
    public int ClosingDay { get; set; } = 10;

    [Range(1, 31)]
    public int DueDay { get; set; } = 17;

    public string? DefaultWalletId { get; set; }
    public string? CorId { get; set; }
}

public record UpdateCreditCardRequest
{
    [Required]
    [StringLength(CreditCard.MaxNameLength, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(CreditCard.MaxNicknameLength)]
    public string? Nickname { get; set; }

    public CardBrand Brand { get; set; } = CardBrand.Mastercard;

    [StringLength(4, MinimumLength = 4)]
    public string? LastFourDigits { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal CreditLimit { get; set; }

    [Range(1, 31)]
    public int ClosingDay { get; set; } = 10;

    [Range(1, 31)]
    public int DueDay { get; set; } = 17;

    public string? DefaultWalletId { get; set; }
    public string? CorId { get; set; }
}
