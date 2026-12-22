namespace Fin.Domain.ValueObjects;

/// <summary>
/// Deterministic credit card billing cycle resolver.
/// Rule: purchaseDate.Day &lt;= effectiveClosingDay falls in the current month cycle;
/// purchaseDate.Day &gt; effectiveClosingDay falls in the next month cycle.
/// BestPurchaseDay = ClosingDay + 1 (wrapping 31 -&gt; 1).
/// </summary>
public sealed record BillingCycle(int Year, int Month, DateTime ClosingDate, DateTime DueDate)
{
    public string Competence => $"{Year:D4}-{Month:D2}";

    public static BillingCycle ResolveForPurchase(DateTime purchaseDateUtc, int closingDay, int dueDay)
    {
        var dayInMonth = Math.Min(closingDay, DateTime.DaysInMonth(purchaseDateUtc.Year, purchaseDateUtc.Month));
        var baseMonth = purchaseDateUtc.Day <= dayInMonth
            ? new DateTime(purchaseDateUtc.Year, purchaseDateUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)
            : new DateTime(purchaseDateUtc.Year, purchaseDateUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

        return ForMonth(baseMonth.Year, baseMonth.Month, closingDay, dueDay);
    }

    public static BillingCycle ForMonth(int year, int month, int closingDay, int dueDay)
    {
        if (month < 1 || month > 12)
            throw new ArgumentOutOfRangeException(nameof(month));

        var clampedClose = Math.Min(closingDay, DateTime.DaysInMonth(year, month));
        var closingDate = new DateTime(year, month, clampedClose, 0, 0, 0, DateTimeKind.Utc);

        var dueMonthBase = dueDay <= closingDay
            ? new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1)
            : new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);

        var clampedDue = Math.Min(dueDay, DateTime.DaysInMonth(dueMonthBase.Year, dueMonthBase.Month));
        var dueDate = new DateTime(dueMonthBase.Year, dueMonthBase.Month, clampedDue, 0, 0, 0, DateTimeKind.Utc);

        return new BillingCycle(year, month, closingDate, dueDate);
    }

    public BillingCycle NextCycle(int closingDay, int dueDay)
    {
        var next = new DateTime(Year, Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        return ForMonth(next.Year, next.Month, closingDay, dueDay);
    }

    public static int CalculateBestPurchaseDay(int closingDay)
        => closingDay >= 31 ? 1 : closingDay + 1;
}
