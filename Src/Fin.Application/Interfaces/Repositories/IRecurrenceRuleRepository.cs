using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface IRecurrenceRuleRepository
{
    Task<IReadOnlyList<RecurrenceRule>> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<RecurrenceRule>> GetAllActiveAsync(CancellationToken ct = default);
    Task<RecurrenceRule?> GetByIdAsync(string id, string userId, bool includeHistory = false, CancellationToken ct = default);
    Task<bool> ExistsCycleTransactionAsync(string recurrenceRuleId, string competence, CancellationToken ct = default);
    Task<bool> AddAsync(RecurrenceRule rule, CancellationToken ct = default);
    Task<bool> UpdateAsync(RecurrenceRule rule, CancellationToken ct = default);
    Task<bool> AddAmountHistoryAsync(RecurrenceAmountHistory history, CancellationToken ct = default);
    Task<bool> DeleteAsync(RecurrenceRule rule, CancellationToken ct = default);
}
