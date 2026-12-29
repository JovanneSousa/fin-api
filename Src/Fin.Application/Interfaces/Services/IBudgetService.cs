using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IBudgetService
{
    Task<MonthlyBudgetsResponse?> GetMonthlyBudgetsAsync(string userId, string? competence = null, CancellationToken ct = default);
    Task<CategoryBudgetItemResponse?> CreateBudgetAsync(string userId, CreateCategoryBudgetRequest request, CancellationToken ct = default);
    Task<CategoryBudgetItemResponse?> UpdateBudgetAsync(string userId, string budgetId, UpdateCategoryBudgetRequest request, CancellationToken ct = default);
    Task<bool> DeleteBudgetAsync(string userId, string budgetId, CancellationToken ct = default);
    Task<CopyPreviousBudgetsResponse?> CopyFromPreviousMonthAsync(string userId, CopyPreviousBudgetsRequest request, CancellationToken ct = default);
}
