using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public record ReportWalletSnapshotRow(
    string WalletId,
    string Name,
    string? Nickname,
    WalletType Type,
    decimal InitialBalance,
    decimal ReservedBalance,
    decimal SettledDelta);

public record ReportTransactionRow(
    string Id,
    string Titulo,
    decimal Valor,
    TransacaoType Type,
    TransactionNature Nature,
    TransactionStatus Status,
    DateTime DataMovimentacao,
    string Competence,
    string CategoriaId,
    string? CategoriaName,
    string? WalletId,
    string? WalletName,
    string? InvoiceId,
    string? CreditCardId,
    string? CreditCardName,
    string? RecurrenceRuleId,
    string? InstallmentPlanId);

public record ReportInvoiceRow(
    string Id,
    string CreditCardId,
    string CreditCardName,
    string? DefaultWalletId,
    string Competence,
    DateTime ClosingDate,
    DateTime DueDate,
    InvoiceStatus Status,
    decimal TotalAmount,
    decimal CarriedOverAmount,
    decimal PaidAmount);

public interface IReportQueryRepository
{
    Task<IReadOnlyList<ReportWalletSnapshotRow>> GetWalletsCashAsOfAsync(
        string userId,
        DateTime exclusiveEndUtc,
        string? walletId = null,
        CancellationToken ct = default);

    Task<decimal> GetTotalUnpaidCreditCardPassivesAsync(
        string userId,
        DateTime? asOfUtc = null,
        string? walletId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReportInvoiceRow>> GetUnpaidInvoicesAsync(
        string userId,
        DateTime? fromDueDateUtc = null,
        DateTime? toDueDateExclusiveUtc = null,
        string? walletId = null,
        string? creditCardId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReportTransactionRow>> GetTransactionsInPeriodAsync(
        string userId,
        DateTime startUtc,
        DateTime endExclusiveUtc,
        AccountingRegime regime = AccountingRegime.Accrual,
        string? walletId = null,
        string? creditCardId = null,
        string? categoryId = null,
        bool includePendingOnly = false,
        CancellationToken ct = default);

    Task<IReadOnlyList<RecurrenceRule>> GetActiveRecurrenceRulesAsync(
        string userId,
        string? walletId = null,
        string? creditCardId = null,
        CancellationToken ct = default);

    Task<HashSet<(string RecurrenceRuleId, string Competence)>> GetMaterializedRecurrenceKeysAsync(
        string userId,
        IReadOnlyCollection<string> competences,
        CancellationToken ct = default);

    Task<decimal> GetNetSavingsTransfersInPeriodAsync(
        string userId,
        DateTime startUtc,
        DateTime endExclusiveUtc,
        CancellationToken ct = default);

    Task<decimal> GetNetNonSavingsReserveMovementsInCompetenceAsync(
        string userId,
        string competence,
        CancellationToken ct = default);
}
