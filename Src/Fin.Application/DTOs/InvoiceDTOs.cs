using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public class InvoiceCategorySummaryResponse
{
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class InvoicePaymentResponse
{
    public string Id { get; set; } = string.Empty;
    public string WalletId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
}

public class InvoiceItemResponse
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public TransactionNature Nature { get; set; }
    public DateTime TransactionDate { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int? InstallmentCurrent { get; set; }
    public int? InstallmentsTotal { get; set; }
    public string? InstallmentPlanId { get; set; }
}

public class InvoiceResponse
{
    public string Id { get; set; } = string.Empty;
    public string CreditCardId { get; set; } = string.Empty;
    public string? CreditCardName { get; set; }
    public string Competence { get; set; } = string.Empty;
    public DateTime ClosingDate { get; set; }
    public DateTime DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal CarriedOverAmount { get; set; }
    public decimal NetDueAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingBalance { get; set; }
    public List<InvoiceCategorySummaryResponse> ByCategory { get; set; } = new();
    public List<InvoiceItemResponse> Items { get; set; } = new();
    public List<InvoicePaymentResponse> Payments { get; set; } = new();
}

public class InvoiceTimelineItemResponse
{
    public string Id { get; set; } = string.Empty;
    public string Competence { get; set; } = string.Empty;
    public DateTime ClosingDate { get; set; }
    public DateTime DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal CarriedOverAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingBalance { get; set; }
}

public record PayInvoiceRequest
{
    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    public string? WalletId { get; set; }
    public DateTime? PaymentDate { get; set; }
}

public record UpdateInvoicePaymentRequest
{
    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    public string? WalletId { get; set; }
    public DateTime? PaymentDate { get; set; }
}

public record InvoiceRefundRequest
{
    [Required]
    [StringLength(255, MinimumLength = 2)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [Required]
    public string CategoryId { get; set; } = string.Empty;

    public DateTime? RefundDate { get; set; }
}

public record AnticipateInstallmentsRequest
{
    [Required]
    [MinLength(1)]
    public List<string> TransactionIds { get; set; } = new();

    [Range(0, double.MaxValue)]
    public decimal DiscountAmount { get; set; }

    public string? DiscountCategoryId { get; set; }
}
