using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class PatrimonyReportService : BaseService, IPatrimonyReportService
{
    private readonly IReportQueryRepository _reportRepository;
    private readonly IMonthlySnapshotService _snapshotService;

    public PatrimonyReportService(
        IReportQueryRepository reportRepository,
        IMonthlySnapshotService snapshotService,
        INotificador notificador,
        ILogger<PatrimonyReportService>? logger = null)
        : base(notificador, logger)
    {
        _reportRepository = reportRepository;
        _snapshotService = snapshotService;
    }

    public async Task<NetWorthResponse> GetNetWorthAsync(string userId, int months = 12, CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var nextMonthStartUtc = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

        var wallets = await ExecuteAsync(async () =>
            await _reportRepository.GetWalletsCashAsOfAsync(userId, nextMonthStartUtc, walletId: null, ct))
            ?? Array.Empty<ReportWalletSnapshotRow>();

        var breakdown = wallets.Select(w =>
        {
            var real = RoundMoney(w.InitialBalance + w.SettledDelta);
            var reserved = RoundMoney(w.ReservedBalance);
            return new WalletNetWorthBreakdownDto
            {
                WalletId = w.WalletId,
                Name = w.Nickname ?? w.Name,
                Type = w.Type,
                RealBalance = real,
                ReservedBalance = reserved,
                AvailableBalance = RoundMoney(real - reserved)
            };
        }).ToList();

        var totalCash = RoundMoney(breakdown.Sum(w => w.RealBalance));
        var reservedCash = RoundMoney(breakdown.Sum(w => w.ReservedBalance));
        var availableCash = RoundMoney(totalCash - reservedCash);
        var creditCardPassives = await ExecuteAsync(async () =>
            await _reportRepository.GetTotalUnpaidCreditCardPassivesAsync(userId, asOfUtc: null, walletId: null, ct));
        var netWorth = RoundMoney(totalCash - creditCardPassives);

        var grossTotal = Math.Max(0m, availableCash) + Math.Max(0m, reservedCash) + Math.Max(0m, creditCardPassives);
        var distribution = new List<LiquidityDistributionItemDto>
        {
            new()
            {
                Key = "available_cash",
                Label = "Caixa livre",
                Amount = availableCash,
                Percentage = grossTotal > 0m ? RoundMoney((Math.Max(0m, availableCash) / grossTotal) * 100m) : 0m,
                IsLiability = false
            },
            new()
            {
                Key = "reserved_cash",
                Label = "Caixinhas (reservas)",
                Amount = reservedCash,
                Percentage = grossTotal > 0m ? RoundMoney((Math.Max(0m, reservedCash) / grossTotal) * 100m) : 0m,
                IsLiability = false
            },
            new()
            {
                Key = "credit_card_passives",
                Label = "Passivos de cartão",
                Amount = creditCardPassives,
                Percentage = grossTotal > 0m ? RoundMoney((Math.Max(0m, creditCardPassives) / grossTotal) * 100m) : 0m,
                IsLiability = true
            }
        };

        var history = await _snapshotService.EnsureHistoryAndGetAsync(userId, months, ct);

        return new NetWorthResponse
        {
            TotalCash = totalCash,
            AvailableCash = availableCash,
            ReservedCash = reservedCash,
            InvestmentsTotal = 0m,
            CreditCardPassives = creditCardPassives,
            ActiveDebtsTotal = 0m,
            NetWorth = netWorth,
            LiquidityDistribution = distribution,
            WalletBreakdown = breakdown,
            History = history
        };
    }

    public async Task<CashFlowForecastResponse> GetCashFlowForecastAsync(
        string userId,
        int months = 6,
        string? walletId = null,
        CancellationToken ct = default)
    {
        var horizonMonths = Math.Clamp(months, 1, 12);
        var nowUtc = DateTime.UtcNow;
        var currentMonthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStart = currentMonthStart.AddMonths(1);
        var horizonEndExclusive = currentMonthStart.AddMonths(horizonMonths);

        var wallets = await ExecuteAsync(async () =>
            await _reportRepository.GetWalletsCashAsOfAsync(userId, nextMonthStart, walletId, ct))
            ?? Array.Empty<ReportWalletSnapshotRow>();
        var openingBalance = RoundMoney(wallets.Sum(w => w.InitialBalance + w.SettledDelta));

        var pendingTxs = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId,
                currentMonthStart,
                horizonEndExclusive,
                AccountingRegime.Cash,
                walletId: walletId,
                includePendingOnly: true,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var unpaidInvoices = await ExecuteAsync(async () =>
            await _reportRepository.GetUnpaidInvoicesAsync(
                userId,
                fromDueDateUtc: null,
                toDueDateExclusiveUtc: horizonEndExclusive,
                walletId: walletId,
                ct: ct))
            ?? Array.Empty<ReportInvoiceRow>();

        var activeRules = await ExecuteAsync(async () =>
            await _reportRepository.GetActiveRecurrenceRulesAsync(userId, walletId, ct: ct))
            ?? Array.Empty<RecurrenceRule>();

        var competences = Enumerable.Range(0, horizonMonths)
            .Select(i => Transacao.FormatCompetence(currentMonthStart.AddMonths(i)))
            .ToList();

        var materializedKeys = await ExecuteAsync(async () =>
            await _reportRepository.GetMaterializedRecurrenceKeysAsync(userId, competences, ct))
            ?? new HashSet<(string, string)>();

        var runningBalance = openingBalance;
        var lowestBalance = openingBalance;
        string? firstNegativeMonth = null;
        var monthDtos = new List<CashFlowForecastMonthDto>(horizonMonths);

        for (var i = 0; i < horizonMonths; i++)
        {
            var mStart = currentMonthStart.AddMonths(i);
            var mEndExclusive = mStart.AddMonths(1);
            var mEndInclusive = mEndExclusive.AddDays(-1);
            var comp = competences[i];

            var scheduledIncome = pendingTxs
                .Where(t => t.DataMovimentacao >= mStart && t.DataMovimentacao < mEndExclusive
                            && (t.Type == TransacaoType.Renda || t.Nature == TransactionNature.Refund))
                .Sum(t => t.Valor);

            var scheduledExpense = pendingTxs
                .Where(t => t.DataMovimentacao >= mStart && t.DataMovimentacao < mEndExclusive
                            && t.Type == TransacaoType.Despesa && t.Nature != TransactionNature.Refund)
                .Sum(t => t.Valor);

            var invoicesDue = unpaidInvoices
                .Where(inv => i == 0
                    ? inv.DueDate < mEndExclusive
                    : inv.DueDate >= mStart && inv.DueDate < mEndExclusive)
                .Sum(inv => Math.Max(0m, inv.TotalAmount + inv.CarriedOverAmount - inv.PaidAmount));

            var projectedRecIncome = 0m;
            var projectedRecExpense = 0m;

            foreach (var rule in activeRules)
            {
                var occurrences = rule.ProjectOccurrences(mStart, mEndInclusive);
                foreach (var occ in occurrences)
                {
                    if (materializedKeys.Contains((rule.Id, occ.Competence)))
                        continue;

                    if (rule.Type == TransacaoType.Renda)
                        projectedRecIncome += rule.CurrentAmount;
                    else
                        projectedRecExpense += rule.CurrentAmount;
                }
            }

            scheduledIncome = RoundMoney(scheduledIncome);
            scheduledExpense = RoundMoney(scheduledExpense);
            invoicesDue = RoundMoney(invoicesDue);
            projectedRecIncome = RoundMoney(projectedRecIncome);
            projectedRecExpense = RoundMoney(projectedRecExpense);

            var totalInflows = RoundMoney(scheduledIncome + projectedRecIncome);
            var totalOutflows = RoundMoney(scheduledExpense + invoicesDue + projectedRecExpense);
            var netFlow = RoundMoney(totalInflows - totalOutflows);
            var closingBalance = RoundMoney(runningBalance + netFlow);
            var isNegative = closingBalance < 0m;

            if (closingBalance < lowestBalance)
                lowestBalance = closingBalance;
            if (isNegative && firstNegativeMonth is null)
                firstNegativeMonth = comp;

            monthDtos.Add(new CashFlowForecastMonthDto
            {
                Competence = comp,
                OpeningBalance = runningBalance,
                ScheduledIncome = scheduledIncome,
                ProjectedRecurringIncome = projectedRecIncome,
                TotalInflows = totalInflows,
                ScheduledExpense = scheduledExpense,
                InvoicesDue = invoicesDue,
                ProjectedRecurringExpense = projectedRecExpense,
                TotalOutflows = totalOutflows,
                NetFlow = netFlow,
                ClosingBalance = closingBalance,
                IsNegativeRisk = isNegative
            });

            runningBalance = closingBalance;
        }

        return new CashFlowForecastResponse
        {
            HorizonMonths = horizonMonths,
            WalletId = walletId,
            OpeningBalance = openingBalance,
            LowestProjectedBalance = lowestBalance,
            HasNegativeBalanceRisk = firstNegativeMonth is not null,
            FirstNegativeMonth = firstNegativeMonth,
            Months = monthDtos
        };
    }

    private static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
