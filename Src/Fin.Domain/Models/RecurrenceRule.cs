using Fin.Domain.Enums;
using Fin.Domain.Services;

namespace Fin.Domain.Models;

public class RecurrenceRule : Entity
{
    public const int MaxTitleLength = 255;

    public string UserId { get; set; } = string.Empty;
    public TransacaoType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Monthly;
    public RecurrenceDayRule DayRule { get; set; } = RecurrenceDayRule.FixedDay;
    public int BillingDay { get; set; } = 1;
    public bool AutoSettle { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public Categoria? Category { get; set; }
    public string? WalletId { get; set; }
    public Wallet? Wallet { get; set; }
    public string? CreditCardId { get; set; }
    public CreditCard? CreditCard { get; set; }
    public RecurrenceStatus Status { get; set; } = RecurrenceStatus.Active;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? LastGeneratedCompetence { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Transacao> Transactions { get; set; } = new List<Transacao>();
    public ICollection<RecurrenceAmountHistory> AmountHistory { get; set; } = new List<RecurrenceAmountHistory>();

    public void Pause()
    {
        if (Status == RecurrenceStatus.Active)
        {
            Status = RecurrenceStatus.Paused;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public void Resume()
    {
        if (Status == RecurrenceStatus.Paused)
        {
            Status = RecurrenceStatus.Active;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public void Cancel(DateTime? endDate = null)
    {
        Status = RecurrenceStatus.Cancelled;
        EndDate = endDate.HasValue ? DateTime.SpecifyKind(endDate.Value, DateTimeKind.Utc) : DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public RecurrenceAmountHistory UpdateAmount(decimal newAmount, DateTime? effectiveFrom = null)
    {
        if (newAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(newAmount), "Amount must be greater than zero.");

        var now = DateTime.UtcNow;
        var history = new RecurrenceAmountHistory
        {
            RecurrenceRuleId = Id,
            PreviousAmount = CurrentAmount,
            NewAmount = newAmount,
            EffectiveFrom = effectiveFrom.HasValue
                ? DateTime.SpecifyKind(effectiveFrom.Value, DateTimeKind.Utc)
                : now,
            ChangedAt = now
        };

        CurrentAmount = newAmount;
        UpdatedAt = now;
        AmountHistory.Add(history);
        return history;
    }

    public DateTime CalculateDueDateForMonth(int year, int month)
        => BusinessDayCalculator.ResolveBillingDate(year, month, DayRule, BillingDay);

    public bool IsDueInMonth(int year, int month)
    {
        if (Status != RecurrenceStatus.Active)
            return false;

        var dueDate = CalculateDueDateForMonth(year, month);
        var startDay = DateTime.SpecifyKind(StartDate.Date, DateTimeKind.Utc);
        if (dueDate.Date < startDay)
            return false;

        if (EndDate.HasValue && dueDate.Date > DateTime.SpecifyKind(EndDate.Value.Date, DateTimeKind.Utc))
            return false;

        var monthsDiff = ((year - startDay.Year) * 12) + (month - startDay.Month);
        if (monthsDiff < 0)
            return false;

        return Frequency switch
        {
            RecurrenceFrequency.Monthly => true,
            RecurrenceFrequency.Quarterly => monthsDiff % 3 == 0,
            RecurrenceFrequency.Semiannual => monthsDiff % 6 == 0,
            RecurrenceFrequency.Annual => monthsDiff % 12 == 0,
            RecurrenceFrequency.Weekly => true,
            RecurrenceFrequency.Biweekly => true,
            _ => false
        };
    }

    public IReadOnlyList<(DateTime DueDate, string Competence, decimal Amount)> ProjectOccurrences(DateTime start, DateTime end)
    {
        if (Status != RecurrenceStatus.Active || start > end)
            return Array.Empty<(DateTime, string, decimal)>();

        var startUtc = DateTime.SpecifyKind(start.Date, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(end.Date, DateTimeKind.Utc);
        var ruleStart = DateTime.SpecifyKind(StartDate.Date, DateTimeKind.Utc);
        var ruleEnd = EndDate.HasValue ? DateTime.SpecifyKind(EndDate.Value.Date, DateTimeKind.Utc) : (DateTime?)null;

        var occurrences = new List<(DateTime, string, decimal)>();

        if (Frequency is RecurrenceFrequency.Weekly or RecurrenceFrequency.Biweekly)
        {
            var stepDays = Frequency == RecurrenceFrequency.Weekly ? 7 : 14;
            var cursor = ruleStart;
            while (cursor < startUtc)
                cursor = cursor.AddDays(stepDays);

            while (cursor <= endUtc && (!ruleEnd.HasValue || cursor <= ruleEnd.Value))
            {
                var competence = $"{cursor:yyyy-MM-dd}";
                occurrences.Add((cursor, competence, CurrentAmount));
                cursor = cursor.AddDays(stepDays);
            }

            return occurrences;
        }

        var cursorMonth = new DateTime(startUtc.Year, startUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var lastMonth = new DateTime(endUtc.Year, endUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        while (cursorMonth <= lastMonth)
        {
            if (IsDueInMonth(cursorMonth.Year, cursorMonth.Month))
            {
                var dueDate = CalculateDueDateForMonth(cursorMonth.Year, cursorMonth.Month);
                if (dueDate >= startUtc && dueDate <= endUtc)
                    occurrences.Add((dueDate, Transacao.FormatCompetence(dueDate), CurrentAmount));
            }

            cursorMonth = cursorMonth.AddMonths(1);
        }

        return occurrences;
    }

    public Transacao CreateCycleTransaction(DateTime dueDate, string competence, DateTime utcNow)
    {
        var status = AutoSettle && dueDate.Date <= utcNow.Date
            ? TransactionStatus.Settled
            : TransactionStatus.Pending;

        return new Transacao
        {
            UserId = UserId,
            Type = Type,
            Nature = Type == TransacaoType.Renda ? TransactionNature.Income : TransactionNature.Expense,
            Status = status,
            Origin = EntryOrigin.Recurrence,
            Titulo = Title,
            Valor = CurrentAmount,
            CategoriaId = CategoryId,
            WalletId = WalletId,
            RecurrenceRuleId = Id,
            DataMovimentacao = DateTime.SpecifyKind(dueDate, DateTimeKind.Utc),
            Competence = competence,
            IsRecurring = true,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };
    }
}
