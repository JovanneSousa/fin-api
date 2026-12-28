namespace Fin.Domain.Models;

public class MonthlySnapshot : Entity
{
    public string UserId { get; set; } = string.Empty;
    public Usuario? Usuario { get; set; }

    /// <summary>Competência no formato YYYY-MM (ex.: 2026-12).</summary>
    public string Competence { get; set; } = string.Empty;

    public decimal TotalCash { get; set; }
    public decimal AvailableCash { get; set; }
    public decimal ReservedCash { get; set; }
    public decimal InvestmentsTotal { get; set; }
    public decimal CreditCardPassives { get; set; }
    public decimal ActiveDebtsTotal { get; set; }
    public decimal NetWorth { get; set; }

    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public decimal SavingsAmount { get; set; }
    public decimal SavingsRate { get; set; }

    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;

    public void UpdateMetrics(
        decimal totalCash,
        decimal reservedCash,
        decimal creditCardPassives,
        decimal totalIncome,
        decimal totalExpense,
        decimal investmentsTotal = 0m,
        decimal activeDebtsTotal = 0m,
        DateTime? calculatedAtUtc = null)
    {
        TotalCash = RoundMoney(totalCash);
        ReservedCash = RoundMoney(Math.Max(0m, reservedCash));
        AvailableCash = RoundMoney(TotalCash - ReservedCash);
        InvestmentsTotal = RoundMoney(Math.Max(0m, investmentsTotal));
        CreditCardPassives = RoundMoney(Math.Max(0m, creditCardPassives));
        ActiveDebtsTotal = RoundMoney(Math.Max(0m, activeDebtsTotal));
        NetWorth = RoundMoney(TotalCash + InvestmentsTotal - CreditCardPassives - ActiveDebtsTotal);

        TotalIncome = RoundMoney(Math.Max(0m, totalIncome));
        TotalExpense = RoundMoney(Math.Max(0m, totalExpense));
        SavingsAmount = RoundMoney(TotalIncome - TotalExpense);
        SavingsRate = TotalIncome > 0m
            ? Math.Round((SavingsAmount / TotalIncome) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;

        CalculatedAt = calculatedAtUtc ?? DateTime.UtcNow;
    }

    private static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
