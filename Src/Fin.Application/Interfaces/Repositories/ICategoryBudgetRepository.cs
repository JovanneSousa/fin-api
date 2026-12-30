using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface ICategoryBudgetRepository
{
    Task<IReadOnlyList<CategoryBudget>> GetByCompetenceAsync(string userId, string competence, bool asNoTracking = true, bool includeCategoryDetails = true, CancellationToken ct = default);
    Task<CategoryBudget?> GetByIdAsync(string id, string userId, bool asNoTracking = true, bool includeCategoryDetails = true, CancellationToken ct = default);
    Task<CategoryBudget?> GetByCategoryAndCompetenceAsync(string userId, string categoryId, string competence, bool asNoTracking = true, CancellationToken ct = default);
    Task<bool> AddAsync(CategoryBudget budget, CancellationToken ct = default);
    Task<bool> AddRangeAsync(IEnumerable<CategoryBudget> budgets, CancellationToken ct = default);
    Task<bool> UpdateAsync(CategoryBudget budget, CancellationToken ct = default);
    Task<bool> UpdateRangeAsync(IEnumerable<CategoryBudget> budgets, CancellationToken ct = default);
    Task<bool> DeleteAsync(CategoryBudget budget, CancellationToken ct = default);
}
