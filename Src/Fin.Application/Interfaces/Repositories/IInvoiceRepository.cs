using Fin.Domain.Models;
using Fin.Domain.ValueObjects;

namespace Fin.Application.Interfaces.Repositories;

public interface IInvoiceRepository
{
    Task<Invoice> GetOrCreateForCycleAsync(CreditCard card, BillingCycle cycle, CancellationToken ct = default);
    Task<Invoice?> GetByIdAsync(string id, string userId, bool includeDetails = true, CancellationToken ct = default);
    Task<Invoice?> GetByCardAndCompetenceAsync(string creditCardId, string userId, string competence, bool includeDetails = true, CancellationToken ct = default);
    Task<IReadOnlyList<Invoice>> GetTimelineByCardAsync(string creditCardId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Transacao>> GetTransactionsByIdsAsync(string userId, IEnumerable<string> transactionIds, CancellationToken ct = default);
    Task<IReadOnlyList<Transacao>> GetTransactionsByInvoiceIdAsync(string invoiceId, CancellationToken ct = default);
    Task<bool> AddPaymentAsync(InvoicePayment payment, CancellationToken ct = default);
    Task<bool> UpdatePaymentAsync(InvoicePayment payment, CancellationToken ct = default);
    Task<bool> RemovePaymentAsync(InvoicePayment payment, CancellationToken ct = default);
    Task<bool> UpdateAsync(Invoice invoice, CancellationToken ct = default);
}
