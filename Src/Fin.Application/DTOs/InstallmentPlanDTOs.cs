using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.DTOs;

public class InstallmentPlanResponse
{
    public string Id { get; set; } = string.Empty;
    public string OriginalDescription { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int TotalInstallments { get; set; }
    public int SettledInstallments { get; set; }
    public int? CompetenceInstallmentNumber { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime LastInstallmentDate { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
    public string? CreditCardName { get; set; }
    public InstallmentPlanStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

public record CreateInstallmentPlanRequest
{
    [Required(ErrorMessage = "A descrição é obrigatória.")]
    [StringLength(Transacao.MaxTituloLength, MinimumLength = Transacao.MinTituloLength)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "O valor total deve ser maior que zero.")]
    public decimal TotalAmount { get; set; }

    [Range(Transacao.MinParcelas, Transacao.MaxParcelas)]
    public int TotalInstallments { get; set; }

    [Required]
    public string CategoryId { get; set; } = string.Empty;

    [Required]
    public DateTime StartDate { get; set; }

    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
    public TransactionStatus FirstInstallmentStatus { get; set; } = TransactionStatus.Settled;
    public EntryOrigin Origin { get; set; } = EntryOrigin.ManualWeb;
    public List<string>? TagIds { get; set; }
}
