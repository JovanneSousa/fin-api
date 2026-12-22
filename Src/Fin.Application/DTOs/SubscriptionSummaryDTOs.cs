using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public class SubscriptionItemSummaryResponse
{
    public string RecurrenceRuleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public decimal MonthlyEquivalent { get; set; }
    public decimal AnnualizedAmount { get; set; }
    public RecurrenceFrequency Frequency { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public string? CreditCardId { get; set; }
    public string? CreditCardName { get; set; }
    public string? WalletId { get; set; }
    public string? WalletName { get; set; }
    public DateTime? NextDueDate { get; set; }
}

public class SubscriptionsSummaryResponse
{
    public int ActiveCount { get; set; }
    public decimal MonthlyTotal { get; set; }
    public decimal AnnualizedTotal { get; set; }
    public List<SubscriptionItemSummaryResponse> Items { get; set; } = new();
}
