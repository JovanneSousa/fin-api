using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IInvoiceService
{
    Task<InvoiceResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> GetByCardAndCompetenceAsync(string cardId, string userId, string competence, CancellationToken ct = default);
    Task<InvoiceResponse?> PayAsync(string invoiceId, PayInvoiceRequest request, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> UpdatePaymentAsync(string invoiceId, string paymentId, UpdateInvoicePaymentRequest request, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> CancelPaymentAsync(string invoiceId, string paymentId, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> CarryOverRemainingBalanceAsync(string invoiceId, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> ApplyRefundAsync(string invoiceId, InvoiceRefundRequest request, string userId, CancellationToken ct = default);
    Task<InvoiceResponse?> AnticipateInstallmentsAsync(string targetOpenInvoiceId, AnticipateInstallmentsRequest request, string userId, CancellationToken ct = default);
}
