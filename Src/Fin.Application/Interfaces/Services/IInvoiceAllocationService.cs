using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Services;

public interface IInvoiceAllocationService
{
    Task<CreditCard?> ValidateActiveCardAsync(
        string creditCardId,
        string userId,
        CancellationToken ct = default);

    Task<IReadOnlyList<string>> AllocateSequentialAsync(
        CreditCard card,
        IReadOnlyList<Transacao> transactions,
        DateTime startDateUtc,
        CancellationToken ct = default);

    Task<bool> EnsureInvoicesOpenAsync(
        IEnumerable<string?> invoiceIds,
        string userId,
        string errorMessage = "Não é permitido alterar ou excluir lançamentos de uma fatura fechada ou paga.",
        CancellationToken ct = default);

    Task RecalculateInvoicesAsync(
        IEnumerable<string?> invoiceIds,
        string userId,
        CancellationToken ct = default);

    Task<Invoice?> ResolveRefundTargetInvoiceAsync(
        string originalInvoiceId,
        string userId,
        DateTime refundDateUtc,
        CancellationToken ct = default);
}
