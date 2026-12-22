using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface ICreditCardService
{
    Task<IReadOnlyList<CreditCardResponse>> ListAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<CreditCardResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default);
    Task<CreditCardResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default);
    Task<CreditCardResponse?> CreateAsync(CreateCreditCardRequest request, string userId, CancellationToken ct = default);
    Task<CreditCardResponse?> UpdateAsync(string id, UpdateCreditCardRequest request, string userId, CancellationToken ct = default);
    Task<bool> ArchiveAsync(string id, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<InvoiceTimelineItemResponse>> GetTimelineAsync(string cardId, string userId, CancellationToken ct = default);
}
