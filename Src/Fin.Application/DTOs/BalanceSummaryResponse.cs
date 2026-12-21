namespace Fin.Application.DTOs;

public class BalanceSummaryResponse
{
    public decimal RealBalance { get; set; }
    public decimal ProjectedBalance { get; set; }
    public decimal PendingIncome { get; set; }
    public decimal PendingExpense { get; set; }
}
