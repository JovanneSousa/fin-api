using Fin.Domain.Enums;

namespace Fin.Domain.Services;

/// <summary>
/// Pure domain helper for resolving recurrence billing dates.
/// v1 considers Monday-Friday as business days (no holidays).
/// </summary>
public static class BusinessDayCalculator
{
    public static DateTime ResolveBillingDate(int year, int month, RecurrenceDayRule rule, int billingDay)
    {
        if (month < 1 || month > 12)
            throw new ArgumentOutOfRangeException(nameof(month));

        return rule switch
        {
            RecurrenceDayRule.FixedDay => ResolveFixedDay(year, month, billingDay),
            RecurrenceDayRule.NthBusinessDay => GetNthBusinessDay(year, month, billingDay),
            RecurrenceDayRule.LastBusinessDay => GetLastBusinessDay(year, month),
            _ => throw new ArgumentOutOfRangeException(nameof(rule))
        };
    }

    public static bool IsBusinessDay(DateTime date)
        => date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;

    private static DateTime ResolveFixedDay(int year, int month, int billingDay)
    {
        var clampedDay = Math.Clamp(billingDay, 1, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, clampedDay, 0, 0, 0, DateTimeKind.Utc);
    }

    private static DateTime GetNthBusinessDay(int year, int month, int n)
    {
        var target = Math.Max(1, n);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var count = 0;
        DateTime lastBusiness = new(year, month, 1, 0, 0, 0, DateTimeKind.Utc);

        for (var day = 1; day <= daysInMonth; day++)
        {
            var current = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
            if (!IsBusinessDay(current))
                continue;

            lastBusiness = current;
            count++;
            if (count == target)
                return current;
        }

        return lastBusiness;
    }

    private static DateTime GetLastBusinessDay(int year, int month)
    {
        var daysInMonth = DateTime.DaysInMonth(year, month);
        for (var day = daysInMonth; day >= 1; day--)
        {
            var current = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
            if (IsBusinessDay(current))
                return current;
        }

        return new DateTime(year, month, daysInMonth, 0, 0, 0, DateTimeKind.Utc);
    }
}
