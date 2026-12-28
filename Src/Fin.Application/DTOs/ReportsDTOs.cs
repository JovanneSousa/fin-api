using Fin.Domain.Enums;

namespace Fin.Application.DTOs;

public class MonthlySnapshotDto
{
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
    public DateTime CalculatedAt { get; set; }
}

public class LiquidityDistributionItemDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Percentage { get; set; }
    public bool IsLiability { get; set; }
}

public class WalletNetWorthBreakdownDto
{
    public string WalletId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public WalletType Type { get; set; }
    public decimal RealBalance { get; set; }
    public decimal ReservedBalance { get; set; }
    public decimal AvailableBalance { get; set; }
}

public class NetWorthResponse
{
    public decimal TotalCash { get; set; }
    public decimal AvailableCash { get; set; }
    public decimal ReservedCash { get; set; }
    public decimal InvestmentsTotal { get; set; }
    public decimal CreditCardPassives { get; set; }
    public decimal ActiveDebtsTotal { get; set; }
    public decimal NetWorth { get; set; }
    public IReadOnlyList<LiquidityDistributionItemDto> LiquidityDistribution { get; set; } = Array.Empty<LiquidityDistributionItemDto>();
    public IReadOnlyList<WalletNetWorthBreakdownDto> WalletBreakdown { get; set; } = Array.Empty<WalletNetWorthBreakdownDto>();
    public IReadOnlyList<MonthlySnapshotDto> History { get; set; } = Array.Empty<MonthlySnapshotDto>();
}

public class CashFlowForecastMonthDto
{
    public string Competence { get; set; } = string.Empty;
    public decimal OpeningBalance { get; set; }
    public decimal ScheduledIncome { get; set; }
    public decimal ProjectedRecurringIncome { get; set; }
    public decimal TotalInflows { get; set; }
    public decimal ScheduledExpense { get; set; }
    public decimal InvoicesDue { get; set; }
    public decimal ProjectedRecurringExpense { get; set; }
    public decimal TotalOutflows { get; set; }
    public decimal NetFlow { get; set; }
    public decimal ClosingBalance { get; set; }
    public bool IsNegativeRisk { get; set; }
}

public class CashFlowForecastResponse
{
    public int HorizonMonths { get; set; }
    public string? WalletId { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal LowestProjectedBalance { get; set; }
    public bool HasNegativeBalanceRisk { get; set; }
    public string? FirstNegativeMonth { get; set; }
    public IReadOnlyList<CashFlowForecastMonthDto> Months { get; set; } = Array.Empty<CashFlowForecastMonthDto>();
}

public class FinancialHealthResponse
{
    public string Competence { get; set; } = string.Empty;
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public decimal FixedExpenses { get; set; }
    public decimal VariableExpenses { get; set; }
    public decimal FixedExpenseRatio { get; set; }
    public decimal CommittedIncomeRatio { get; set; }
    public decimal SavingsAmount { get; set; }
    public decimal SavingsRate { get; set; }
    public string HealthStatus { get; set; } = "Healthy";
    public IReadOnlyList<string> Insights { get; set; } = Array.Empty<string>();
}

public class CalendarEventItemDto
{
    public string Id { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty; // PendingTransaction | InvoiceDue | ProjectedRecurrence
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsInflow { get; set; }
    public DateTime Date { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public string? WalletName { get; set; }
    public string? CreditCardName { get; set; }
}

public class CalendarDayDto
{
    public DateTime Date { get; set; }
    public int Day { get; set; }
    public decimal TotalInflows { get; set; }
    public decimal TotalOutflows { get; set; }
    public IReadOnlyList<CalendarEventItemDto> Events { get; set; } = Array.Empty<CalendarEventItemDto>();
}

public class CalendarReportResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string Competence { get; set; } = string.Empty;
    public decimal TotalInflows { get; set; }
    public decimal TotalOutflows { get; set; }
    public IReadOnlyList<CalendarDayDto> Days { get; set; } = Array.Empty<CalendarDayDto>();
}

public class ComparativeReportFilter
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public AccountingRegime Regime { get; set; } = AccountingRegime.Accrual;
    public string? WalletId { get; set; }
    public string? CreditCardId { get; set; }
    public string? CategoryId { get; set; }
}

public class ComparativeMonthlyPointDto
{
    public string Competence { get; set; } = string.Empty;
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal NetResult { get; set; }
    public decimal? IncomeVariationPercent { get; set; }
    public decimal? ExpenseVariationPercent { get; set; }
}

public class CategoryDreItemDto
{
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public TransacaoType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal SharePercent { get; set; }
}

public class PeriodComparisonSummaryDto
{
    public DateTime PreviousStartDate { get; set; }
    public DateTime PreviousEndDate { get; set; }
    public decimal PreviousIncome { get; set; }
    public decimal PreviousExpense { get; set; }
    public decimal PreviousNetResult { get; set; }
    public decimal? IncomeChangePercent { get; set; }
    public decimal? ExpenseChangePercent { get; set; }
}

public class ComparativeReportResponse
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public AccountingRegime Regime { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public decimal NetResult { get; set; }
    public PeriodComparisonSummaryDto PreviousPeriod { get; set; } = new();
    public IReadOnlyList<ComparativeMonthlyPointDto> MonthlySeries { get; set; } = Array.Empty<ComparativeMonthlyPointDto>();
    public IReadOnlyList<CategoryDreItemDto> CategoryDre { get; set; } = Array.Empty<CategoryDreItemDto>();
}
