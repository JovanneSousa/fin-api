using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface ICreditCardRepository
{
    Task<IReadOnlyList<CreditCard>> GetActiveByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<CreditCard>> SearchByNameOrNicknameAsync(string userId, string normalizedQuery, CancellationToken ct = default);
    Task<CreditCard?> GetByIdAsync(string id, string userId, bool asNoTracking = false, CancellationToken ct = default);
    Task<decimal> GetCommittedLimitAsync(string creditCardId, CancellationToken ct = default);
    Task<bool> AddAsync(CreditCard card, CancellationToken ct = default);
    Task<bool> UpdateAsync(CreditCard card, CancellationToken ct = default);
}
