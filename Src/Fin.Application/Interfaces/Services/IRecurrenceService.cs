using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IRecurrenceService
{
    Task<IReadOnlyList<RecurrenceRuleResponse>> ListAsync(string userId, CancellationToken ct = default);
    Task<SubscriptionsSummaryResponse> GetSubscriptionsSummaryAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<RecurrenceProjectionItemResponse>> GetProjectionAsync(string userId, DateTime startDate, DateTime endDate, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> CreateAsync(CreateRecurrenceRuleRequest request, string userId, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> UpdateAsync(string id, UpdateRecurrenceRuleRequest request, string userId, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> UpdateAmountAsync(string id, UpdateRecurrenceAmountRequest request, string userId, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> PauseAsync(string id, string userId, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> ResumeAsync(string id, string userId, CancellationToken ct = default);
    Task<RecurrenceRuleResponse?> CancelAsync(string id, string userId, DateTime? endDate = null, CancellationToken ct = default);
    Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default);
    Task<int> GenerateDueTransactionsAsync(DateTime utcNow, CancellationToken ct = default);
}
