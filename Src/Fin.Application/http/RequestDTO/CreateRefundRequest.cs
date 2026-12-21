using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;

namespace Fin.Application.http.RequestDTO;

public record CreateRefundRequest
{
    [Required(ErrorMessage = "A transação original (RelatedTransactionId) é obrigatória para estornos.")]
    public string RelatedTransactionId { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "O valor do estorno deve ser maior que zero.")]
    public decimal Amount { get; set; }

    [Required]
    public DateTime RefundDate { get; set; }

    [StringLength(255)]
    public string? Description { get; set; }

    public EntryOrigin Origin { get; set; } = EntryOrigin.ManualWeb;
}
