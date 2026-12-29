using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class CategoryBudgetRepository : BaseRepository, ICategoryBudgetRepository
{
    public CategoryBudgetRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<CategoryBudget>> GetByCompetenceAsync(
        string userId,
        string competence,
        bool asNoTracking = true,
        bool includeCategoryDetails = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = BuildBaseQuery(userId, asNoTracking, includeCategoryDetails)
                .Where(b => b.Competence == competence);

            return includeCategoryDetails
                ? await query.OrderBy(b => b.Category != null ? b.Category.Name : string.Empty).ToListAsync(ct)
                : await query.ToListAsync(ct);
        });

    public async Task<CategoryBudget?> GetByIdAsync(
        string id,
        string userId,
        bool asNoTracking = true,
        bool includeCategoryDetails = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await BuildBaseQuery(userId, asNoTracking, includeCategoryDetails)
                .FirstOrDefaultAsync(b => b.Id == id, ct));

    private IQueryable<CategoryBudget> BuildBaseQuery(string userId, bool asNoTracking, bool includeCategoryDetails)
    {
        IQueryable<CategoryBudget> query = _context.CategoryBudgets
            .Where(b => b.UserId == userId);

        if (asNoTracking)
            query = query.AsNoTracking();

        if (!includeCategoryDetails)
            return query;

        return query
            .AsSplitQuery()
            .Include(b => b.Category)
                .ThenInclude(c => c!.IconePadrao)
            .Include(b => b.Category)
                .ThenInclude(c => c!.IconeCategoriaUsuario.Where(i => i.UserId == userId))
                    .ThenInclude(i => i.Icone)
            .Include(b => b.Category)
                .ThenInclude(c => c!.CorPadrao)
            .Include(b => b.Category)
                .ThenInclude(c => c!.CorCategoriaUsuarios.Where(cor => cor.UserId == userId))
                    .ThenInclude(cor => cor.Cor)
            .Include(b => b.Category)
                .ThenInclude(c => c!.UserCategoryAllocations.Where(a => a.UserId == userId));
    }

    public async Task<CategoryBudget?> GetByCategoryAndCompetenceAsync(
        string userId,
        string categoryId,
        string competence,
        bool asNoTracking = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<CategoryBudget> query = _context.CategoryBudgets;
            if (asNoTracking)
                query = query.AsNoTracking();

            return await query
                .FirstOrDefaultAsync(
                    b => b.UserId == userId
                         && b.CategoryId == categoryId
                         && b.Competence == competence,
                    ct);
        });

    public async Task<bool> AddAsync(CategoryBudget budget, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            await _context.CategoryBudgets.AddAsync(budget, ct);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> AddRangeAsync(IEnumerable<CategoryBudget> budgets, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            await _context.CategoryBudgets.AddRangeAsync(budgets, ct);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateAsync(CategoryBudget budget, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.CategoryBudgets.Update(budget);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> UpdateRangeAsync(IEnumerable<CategoryBudget> budgets, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.CategoryBudgets.UpdateRange(budgets);
            await SaveChangesAsync();
            return true;
        });

    public async Task<bool> DeleteAsync(CategoryBudget budget, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.CategoryBudgets.Remove(budget);
            await SaveChangesAsync();
            return true;
        });
}
