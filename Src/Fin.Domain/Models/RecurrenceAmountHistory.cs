namespace Fin.Domain.Models;

public class RecurrenceAmountHistory : Entity
{
    public string RecurrenceRuleId { get; set; } = string.Empty;
    public RecurrenceRule RecurrenceRule { get; set; } = null!;
    public decimal PreviousAmount { get; set; }
    public decimal NewAmount { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
