using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class AnalyticsReportService : BaseService, IAnalyticsReportService
{
    private readonly IReportQueryRepository _reportRepository;

    public AnalyticsReportService(
        IReportQueryRepository reportRepository,
        INotificador notificador,
        ILogger<AnalyticsReportService>? logger = null)
        : base(notificador, logger)
    {
        _reportRepository = reportRepository;
    }

    public async Task<FinancialHealthResponse?> GetFinancialHealthAsync(
        string userId,
        string? competence = null,
        CancellationToken ct = default)
    {
        var targetCompetence = string.IsNullOrWhiteSpace(competence)
            ? Transacao.FormatCompetence(DateTime.UtcNow)
            : competence.Trim();

        if (!MonthlySnapshotService.TryParseCompetence(targetCompetence, out var year, out var month))
            return RetornaErroProcessamento<FinancialHealthResponse>("Competência inválida! Use o formato YYYY-MM.");

        var startUtc = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var endExclusiveUtc = startUtc.AddMonths(1);

        var txs = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId, startUtc, endExclusiveUtc, AccountingRegime.Accrual, ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var totalIncome = RoundMoney(txs
            .Where(t => t.Type == TransacaoType.Renda && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor));

        var fixedGross = txs
            .Where(t => t.Type == TransacaoType.Despesa
                        && t.Nature != TransactionNature.Refund
                        && (t.RecurrenceRuleId is not null || t.InstallmentPlanId is not null))
            .Sum(t => t.Valor);

        var variableGross = txs
            .Where(t => t.Type == TransacaoType.Despesa
                        && t.Nature != TransactionNature.Refund
                        && t.RecurrenceRuleId is null
                        && t.InstallmentPlanId is null)
            .Sum(t => t.Valor);

        var refunds = txs
            .Where(t => t.Nature == TransactionNature.Refund)
            .Sum(t => t.Valor);

        var totalExpense = RoundMoney(Math.Max(0m, fixedGross + variableGross - refunds));
        var fixedExpenses = RoundMoney(Math.Min(totalExpense, fixedGross));
        var variableExpenses = RoundMoney(Math.Max(0m, totalExpense - fixedExpenses));

        var savingsAmount = RoundMoney(totalIncome - totalExpense);
        var savingsRate = totalIncome > 0m ? RoundMoney((savingsAmount / totalIncome) * 100m) : 0m;
        var fixedRatio = totalExpense > 0m ? RoundMoney((fixedExpenses / totalExpense) * 100m) : 0m;
        var committedIncomeRatio = totalIncome > 0m ? RoundMoney((fixedExpenses / totalIncome) * 100m) : 0m;

        var healthStatus = totalIncome == 0m && totalExpense == 0m
            ? "Healthy"
            : savingsRate >= 20m
                ? "Healthy"
                : savingsRate >= 0m
                    ? "Attention"
                    : "Critical";

        var insights = new List<string>();
        if (savingsRate >= 20m)
            insights.Add($"Excelente taxa de poupança ({savingsRate:F1}%) na competência {targetCompetence}.");
        else if (savingsRate >= 0m && totalIncome > 0m)
            insights.Add($"Taxa de poupança moderada ({savingsRate:F1}%). Meta recomendada: acima de 20%.");
        else if (savingsAmount < 0m)
            insights.Add($"Atenção: despesas superaram as receitas em {Math.Abs(savingsAmount):C2} nesta competência.");

        if (committedIncomeRatio > 60m)
            insights.Add($"Renda comprometida com despesas fixas e parcelas está alta ({committedIncomeRatio:F1}%).");
        else if (fixedExpenses > 0m && totalIncome > 0m)
            insights.Add($"Despesas fixas e parcelas representam {committedIncomeRatio:F1}% da sua renda.");

        return new FinancialHealthResponse
        {
            Competence = targetCompetence,
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            FixedExpenses = fixedExpenses,
            VariableExpenses = variableExpenses,
            FixedExpenseRatio = fixedRatio,
            CommittedIncomeRatio = committedIncomeRatio,
            SavingsAmount = savingsAmount,
            SavingsRate = savingsRate,
            HealthStatus = healthStatus,
            Insights = insights
        };
    }

    public async Task<CalendarReportResponse?> GetCalendarAsync(
        string userId,
        int year,
        int month,
        string? walletId = null,
        string? creditCardId = null,
        CancellationToken ct = default)
    {
        if (year < 2000 || year > 2100 || month < 1 || month > 12)
            return RetornaErroProcessamento<CalendarReportResponse>("Ano ou mês inválido para o calendário financeiro.");

        var monthStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthEndExclusive = monthStart.AddMonths(1);
        var monthEndInclusive = monthEndExclusive.AddDays(-1);
        var competence = Transacao.FormatCompetence(monthStart);

        var events = new List<CalendarEventItemDto>();

        var pendingTxs = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId,
                monthStart,
                monthEndExclusive,
                AccountingRegime.Cash,
                walletId: walletId,
                creditCardId: creditCardId,
                includePendingOnly: true,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        foreach (var tx in pendingTxs)
        {
            events.Add(new CalendarEventItemDto
            {
                Id = tx.Id,
                EventType = "PendingTransaction",
                Title = tx.Titulo,
                Amount = RoundMoney(tx.Valor),
                IsInflow = tx.Type == TransacaoType.Renda || tx.Nature == TransactionNature.Refund,
                Date = tx.DataMovimentacao.Date,
                Status = tx.Status.ToString(),
                CategoryName = tx.CategoriaName,
                WalletName = tx.WalletName,
                CreditCardName = tx.CreditCardName
            });
        }

        var unpaidInvoices = await ExecuteAsync(async () =>
            await _reportRepository.GetUnpaidInvoicesAsync(
                userId,
                fromDueDateUtc: monthStart,
                toDueDateExclusiveUtc: monthEndExclusive,
                walletId: walletId,
                creditCardId: creditCardId,
                ct: ct))
            ?? Array.Empty<ReportInvoiceRow>();

        foreach (var inv in unpaidInvoices)
        {
            var remaining = RoundMoney(Math.Max(0m, inv.TotalAmount + inv.CarriedOverAmount - inv.PaidAmount));
            if (remaining <= 0m) continue;

            events.Add(new CalendarEventItemDto
            {
                Id = inv.Id,
                EventType = "InvoiceDue",
                Title = $"Fatura {inv.CreditCardName} ({inv.Competence})",
                Amount = remaining,
                IsInflow = false,
                Date = inv.DueDate.Date,
                Status = inv.Status.ToString(),
                CreditCardName = inv.CreditCardName
            });
        }

        var activeRules = await ExecuteAsync(async () =>
            await _reportRepository.GetActiveRecurrenceRulesAsync(userId, walletId, creditCardId, ct))
            ?? Array.Empty<RecurrenceRule>();

        var materializedKeys = await ExecuteAsync(async () =>
            await _reportRepository.GetMaterializedRecurrenceKeysAsync(userId, new[] { competence }, ct))
            ?? new HashSet<(string, string)>();

        foreach (var rule in activeRules)
        {
            foreach (var occ in rule.ProjectOccurrences(monthStart, monthEndInclusive))
            {
                if (materializedKeys.Contains((rule.Id, occ.Competence)))
                    continue;

                events.Add(new CalendarEventItemDto
                {
                    Id = $"{rule.Id}:{occ.Competence}",
                    EventType = "ProjectedRecurrence",
                    Title = rule.Title,
                    Amount = RoundMoney(rule.CurrentAmount),
                    IsInflow = rule.Type == TransacaoType.Renda,
                    Date = occ.DueDate.Date,
                    Status = "Projected",
                    CategoryName = rule.Category?.Name,
                    WalletName = rule.Wallet?.Nickname ?? rule.Wallet?.Name,
                    CreditCardName = rule.CreditCard?.Nickname ?? rule.CreditCard?.Name
                });
            }
        }

        var days = events
            .GroupBy(e => e.Date.Date)
            .OrderBy(g => g.Key)
            .Select(g => new CalendarDayDto
            {
                Date = g.Key,
                Day = g.Key.Day,
                TotalInflows = RoundMoney(g.Where(e => e.IsInflow).Sum(e => e.Amount)),
                TotalOutflows = RoundMoney(g.Where(e => !e.IsInflow).Sum(e => e.Amount)),
                Events = g.OrderBy(e => e.IsInflow ? 0 : 1).ThenBy(e => e.Title).ToList()
            })
            .ToList();

        return new CalendarReportResponse
        {
            Year = year,
            Month = month,
            Competence = competence,
            TotalInflows = RoundMoney(days.Sum(d => d.TotalInflows)),
            TotalOutflows = RoundMoney(days.Sum(d => d.TotalOutflows)),
            Days = days
        };
    }

    public async Task<ComparativeReportResponse?> GetComparativeAsync(
        string userId,
        ComparativeReportFilter filter,
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var defaultEnd = new DateTime(nowUtc.Year, nowUtc.Month, DateTime.DaysInMonth(nowUtc.Year, nowUtc.Month), 23, 59, 59, DateTimeKind.Utc);
        var defaultStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);

        var startUtc = NormalizeUtcDate(filter.StartDate ?? defaultStart).Date;
        var endInclusiveUtc = NormalizeUtcDate(filter.EndDate ?? defaultEnd).Date;

        if (startUtc > endInclusiveUtc)
            return RetornaErroProcessamento<ComparativeReportResponse>("A data inicial não pode ser maior que a data final.");

        var endExclusiveUtc = endInclusiveUtc.AddDays(1);
        var spanDays = (endExclusiveUtc - startUtc).Days;
        var prevStartUtc = startUtc.AddDays(-spanDays);
        var prevEndExclusiveUtc = startUtc;

        var currentRows = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId,
                startUtc,
                endExclusiveUtc,
                filter.Regime,
                filter.WalletId,
                filter.CreditCardId,
                filter.CategoryId,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var prevRows = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId,
                prevStartUtc,
                prevEndExclusiveUtc,
                filter.Regime,
                filter.WalletId,
                filter.CreditCardId,
                filter.CategoryId,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var (totalIncome, totalExpense) = AggregateTotals(currentRows);
        var (prevIncome, prevExpense) = AggregateTotals(prevRows);

        var series = BuildMonthlySeries(startUtc, endInclusiveUtc, currentRows);
        var categoryDre = BuildCategoryDre(currentRows, totalIncome, totalExpense);

        return new ComparativeReportResponse
        {
            StartDate = startUtc,
            EndDate = endInclusiveUtc,
            Regime = filter.Regime,
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            NetResult = RoundMoney(totalIncome - totalExpense),
            PreviousPeriod = new PeriodComparisonSummaryDto
            {
                PreviousStartDate = prevStartUtc,
                PreviousEndDate = prevEndExclusiveUtc.AddDays(-1),
                PreviousIncome = prevIncome,
                PreviousExpense = prevExpense,
                PreviousNetResult = RoundMoney(prevIncome - prevExpense),
                IncomeChangePercent = ComputeVariationPercent(prevIncome, totalIncome),
                ExpenseChangePercent = ComputeVariationPercent(prevExpense, totalExpense)
            },
            MonthlySeries = series,
            CategoryDre = categoryDre
        };
    }

    private static (decimal Income, decimal Expense) AggregateTotals(IReadOnlyList<ReportTransactionRow> rows)
    {
        var income = rows
            .Where(t => t.Type == TransacaoType.Renda && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor);

        var grossExpense = rows
            .Where(t => t.Type == TransacaoType.Despesa && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor);

        var refunds = rows
            .Where(t => t.Nature == TransactionNature.Refund)
            .Sum(t => t.Valor);

        return (RoundMoney(income), RoundMoney(Math.Max(0m, grossExpense - refunds)));
    }

    private static IReadOnlyList<ComparativeMonthlyPointDto> BuildMonthlySeries(
        DateTime startUtc,
        DateTime endInclusiveUtc,
        IReadOnlyList<ReportTransactionRow> rows)
    {
        var grouped = rows
            .GroupBy(r => Transacao.FormatCompetence(r.DataMovimentacao))
            .ToDictionary(g => g.Key, g => AggregateTotals(g.ToList()));

        var points = new List<ComparativeMonthlyPointDto>();
        var cursor = new DateTime(startUtc.Year, startUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var lastMonth = new DateTime(endInclusiveUtc.Year, endInclusiveUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        decimal? prevInc = null;
        decimal? prevExp = null;

        while (cursor <= lastMonth)
        {
            var comp = Transacao.FormatCompetence(cursor);
            var (inc, exp) = grouped.TryGetValue(comp, out var t) ? t : (0m, 0m);

            points.Add(new ComparativeMonthlyPointDto
            {
                Competence = comp,
                Income = inc,
                Expense = exp,
                NetResult = RoundMoney(inc - exp),
                IncomeVariationPercent = prevInc.HasValue ? ComputeVariationPercent(prevInc.Value, inc) : null,
                ExpenseVariationPercent = prevExp.HasValue ? ComputeVariationPercent(prevExp.Value, exp) : null
            });

            prevInc = inc;
            prevExp = exp;
            cursor = cursor.AddMonths(1);
        }

        return points;
    }

    private static IReadOnlyList<CategoryDreItemDto> BuildCategoryDre(
        IReadOnlyList<ReportTransactionRow> rows,
        decimal totalIncome,
        decimal totalExpense)
    {
        var byCategory = rows
            .GroupBy(r => new { r.CategoriaId, Name = r.CategoriaName ?? "Sem categoria", r.Type })
            .Select(g =>
            {
                var amount = g.Key.Type == TransacaoType.Renda
                    ? g.Where(x => x.Nature != TransactionNature.Refund).Sum(x => x.Valor)
                    : Math.Max(0m, g.Where(x => x.Nature != TransactionNature.Refund).Sum(x => x.Valor)
                                   - g.Where(x => x.Nature == TransactionNature.Refund).Sum(x => x.Valor));

                var baseTotal = g.Key.Type == TransacaoType.Renda ? totalIncome : totalExpense;
                return new CategoryDreItemDto
                {
                    CategoryId = g.Key.CategoriaId,
                    CategoryName = g.Key.Name,
                    Type = g.Key.Type,
                    Amount = RoundMoney(amount),
                    SharePercent = baseTotal > 0m ? RoundMoney((amount / baseTotal) * 100m) : 0m
                };
            })
            .Where(x => x.Amount > 0m)
            .OrderBy(x => x.Type)
            .ThenByDescending(x => x.Amount)
            .ToList();

        return byCategory;
    }

    private static decimal? ComputeVariationPercent(decimal previous, decimal current)
    {
        if (Math.Abs(previous) < 0.01m)
            return null;

        return RoundMoney(((current - previous) / Math.Abs(previous)) * 100m);
    }

    private static DateTime NormalizeUtcDate(DateTime date)
        => date.Kind == DateTimeKind.Utc ? date : DateTime.SpecifyKind(date, DateTimeKind.Utc);

    private static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
