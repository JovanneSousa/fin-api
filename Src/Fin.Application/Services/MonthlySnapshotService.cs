using System.Globalization;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class MonthlySnapshotService : BaseService, IMonthlySnapshotService
{
    private static readonly TimeSpan CurrentMonthCacheTtl = TimeSpan.FromMinutes(15);

    private readonly IMonthlySnapshotRepository _snapshotRepository;
    private readonly IReportQueryRepository _reportRepository;

    public MonthlySnapshotService(
        IMonthlySnapshotRepository snapshotRepository,
        IReportQueryRepository reportRepository,
        INotificador notificador,
        ILogger<MonthlySnapshotService>? logger = null)
        : base(notificador, logger)
    {
        _snapshotRepository = snapshotRepository;
        _reportRepository = reportRepository;
    }

    public async Task<IReadOnlyList<MonthlySnapshotDto>> EnsureHistoryAndGetAsync(
        string userId,
        int months = 12,
        CancellationToken ct = default)
    {
        var clampedMonths = Math.Clamp(months, 1, 24);
        var nowUtc = DateTime.UtcNow;
        var currentMonthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var startMonth = currentMonthStart.AddMonths(-(clampedMonths - 1));

        var expectedCompetences = Enumerable.Range(0, clampedMonths)
            .Select(i => Transacao.FormatCompetence(startMonth.AddMonths(i)))
            .ToList();

        var fromComp = expectedCompetences.First();
        var toComp = expectedCompetences.Last();

        var existing = await ExecuteAsync(async () =>
            await _snapshotRepository.GetRangeAsync(userId, fromComp, toComp, ct))
            ?? Array.Empty<MonthlySnapshot>();

        var byCompetence = existing.ToDictionary(s => s.Competence, StringComparer.Ordinal);
        var currentComp = Transacao.FormatCompetence(currentMonthStart);

        var result = new List<MonthlySnapshotDto>(clampedMonths);
        foreach (var comp in expectedCompetences)
        {
            var isCurrent = string.Equals(comp, currentComp, StringComparison.Ordinal);
            var hasExisting = byCompetence.TryGetValue(comp, out var snap);

            if (!hasExisting || (isCurrent && (nowUtc - snap!.CalculatedAt) > CurrentMonthCacheTtl))
            {
                var computed = await ComputeAndPersistAsync(userId, comp, isCurrent, nowUtc, ct);
                if (computed is not null)
                {
                    result.Add(ToDto(computed));
                    continue;
                }
            }

            if (snap is not null)
                result.Add(ToDto(snap));
        }

        return result;
    }

    public async Task<MonthlySnapshotDto?> RecalculateMonthAsync(
        string userId,
        string? competence = null,
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var targetCompetence = string.IsNullOrWhiteSpace(competence)
            ? Transacao.FormatCompetence(nowUtc)
            : competence.Trim();

        if (!TryParseCompetence(targetCompetence, out _, out _))
            return RetornaErroProcessamento<MonthlySnapshotDto>("Competência inválida! Use o formato YYYY-MM.");

        var currentCompetence = Transacao.FormatCompetence(nowUtc);
        var isCurrent = string.Equals(targetCompetence, currentCompetence, StringComparison.Ordinal);

        var computed = await ComputeAndPersistAsync(userId, targetCompetence, isCurrent, nowUtc, ct);
        return computed is null ? null : ToDto(computed);
    }

    public async Task<int> ConsolidateAllUsersAsync(DateTime referenceUtc, CancellationToken ct = default)
    {
        var userIds = await ExecuteAsync(async () => await _snapshotRepository.GetActiveUserIdsAsync(ct));
        if (userIds is null || userIds.Count == 0)
            return 0;

        var currentMonthStart = new DateTime(referenceUtc.Year, referenceUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var prevComp = Transacao.FormatCompetence(currentMonthStart.AddMonths(-1));
        var currComp = Transacao.FormatCompetence(currentMonthStart);

        var updatedCount = 0;
        foreach (var userId in userIds)
        {
            if (ct.IsCancellationRequested) break;

            if (await ComputeAndPersistAsync(userId, prevComp, isCurrentMonth: false, referenceUtc, ct) is not null)
                updatedCount++;
            if (await ComputeAndPersistAsync(userId, currComp, isCurrentMonth: true, referenceUtc, ct) is not null)
                updatedCount++;
        }

        return updatedCount;
    }

    private async Task<MonthlySnapshot?> ComputeAndPersistAsync(
        string userId,
        string competence,
        bool isCurrentMonth,
        DateTime calculatedAtUtc,
        CancellationToken ct)
    {
        if (!TryParseCompetence(competence, out var year, out var month))
            return null;

        var monthStartUtc = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStartUtc = monthStartUtc.AddMonths(1);

        var wallets = await ExecuteAsync(async () =>
            await _reportRepository.GetWalletsCashAsOfAsync(userId, nextMonthStartUtc, walletId: null, ct))
            ?? Array.Empty<ReportWalletSnapshotRow>();

        var totalCash = wallets.Sum(w => w.InitialBalance + w.SettledDelta);
        var reservedCash = isCurrentMonth ? wallets.Sum(w => w.ReservedBalance) : 0m;

        var creditCardPassives = await ExecuteAsync(async () =>
            await _reportRepository.GetTotalUnpaidCreditCardPassivesAsync(
                userId,
                asOfUtc: isCurrentMonth ? null : nextMonthStartUtc,
                walletId: null,
                ct));

        var monthTransactions = await ExecuteAsync(async () =>
            await _reportRepository.GetTransactionsInPeriodAsync(
                userId,
                monthStartUtc,
                nextMonthStartUtc,
                AccountingRegime.Accrual,
                ct: ct))
            ?? Array.Empty<ReportTransactionRow>();

        var totalIncome = monthTransactions
            .Where(t => t.Type == TransacaoType.Renda && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor);

        var grossExpense = monthTransactions
            .Where(t => t.Type == TransacaoType.Despesa && t.Nature != TransactionNature.Refund)
            .Sum(t => t.Valor);

        var refunds = monthTransactions
            .Where(t => t.Nature == TransactionNature.Refund)
            .Sum(t => t.Valor);

        var totalExpense = Math.Max(0m, grossExpense - refunds);

        var snapshot = new MonthlySnapshot
        {
            UserId = userId,
            Competence = competence
        };
        snapshot.UpdateMetrics(
            totalCash: totalCash,
            reservedCash: reservedCash,
            creditCardPassives: creditCardPassives,
            totalIncome: totalIncome,
            totalExpense: totalExpense,
            investmentsTotal: 0m,
            activeDebtsTotal: 0m,
            calculatedAtUtc: calculatedAtUtc);

        await ExecuteAsync(async () => await _snapshotRepository.UpsertAsync(snapshot, ct));
        return snapshot;
    }

    internal static MonthlySnapshotDto ToDto(MonthlySnapshot s) => new()
    {
        Competence = s.Competence,
        TotalCash = s.TotalCash,
        AvailableCash = s.AvailableCash,
        ReservedCash = s.ReservedCash,
        InvestmentsTotal = s.InvestmentsTotal,
        CreditCardPassives = s.CreditCardPassives,
        ActiveDebtsTotal = s.ActiveDebtsTotal,
        NetWorth = s.NetWorth,
        TotalIncome = s.TotalIncome,
        TotalExpense = s.TotalExpense,
        SavingsAmount = s.SavingsAmount,
        SavingsRate = s.SavingsRate,
        CalculatedAt = s.CalculatedAt
    };

    internal static bool TryParseCompetence(string competence, out int year, out int month)
    {
        year = 0;
        month = 0;
        if (string.IsNullOrWhiteSpace(competence) || competence.Length != 7 || competence[4] != '-')
            return false;

        return int.TryParse(competence.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out year)
               && int.TryParse(competence.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out month)
               && year >= 2000 && year <= 2100
               && month >= 1 && month <= 12;
    }
}
