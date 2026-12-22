using System.ComponentModel.DataAnnotations;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.DTOs;

public class RecurrenceAmountHistoryResponse
{
    public string Id { get; set; } = string.Empty;
    public decimal PreviousAmount { get; set; }
    public decimal NewAmount { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class RecurrenceRuleResponse
{
    public string Id { get; set; } = string.Empty;
    public TransacaoType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public RecurrenceFrequency Frequency { get; set; }
    public RecurrenceDayRule DayRule { get; set; }
    public int BillingDay { get; set; }
    public bool AutoSettle { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
    public string? CreditCardName { get; set; }
    public RecurrenceStatus Status { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? LastGeneratedCompetence { get; set; }
    public List<RecurrenceAmountHistoryResponse> AmountHistory { get; set; } = new();
}

public class RecurrenceProjectionItemResponse
{
    public string RecurrenceRuleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public TransacaoType Type { get; set; }
    public decimal Amount { get; set; }
    public DateTime DueDate { get; set; }
    public string Competence { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
}

public record CreateRecurrenceRuleRequest
{
    [Required]
    public TransacaoType Type { get; set; }

    [Required]
    [StringLength(RecurrenceRule.MaxTitleLength, MinimumLength = Transacao.MinTituloLength)]
    public string Title { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Monthly;
    public RecurrenceDayRule DayRule { get; set; } = RecurrenceDayRule.FixedDay;
    public int BillingDay { get; set; } = 1;
    public bool AutoSettle { get; set; }

    [Required]
    public string CategoryId { get; set; } = string.Empty;

    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    public DateTime? EndDate { get; set; }
}

public record UpdateRecurrenceRuleRequest
{
    [Required]
    [StringLength(RecurrenceRule.MaxTitleLength, MinimumLength = Transacao.MinTituloLength)]
    public string Title { get; set; } = string.Empty;

    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Monthly;
    public RecurrenceDayRule DayRule { get; set; } = RecurrenceDayRule.FixedDay;
    public int BillingDay { get; set; } = 1;
    public bool AutoSettle { get; set; }

    [Required]
    public string CategoryId { get; set; } = string.Empty;

    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
    public DateTime? EndDate { get; set; }
}

public record UpdateRecurrenceAmountRequest
{
    [Range(0.01, double.MaxValue)]
    public decimal NewAmount { get; set; }

    public DateTime? EffectiveFrom { get; set; }
}
