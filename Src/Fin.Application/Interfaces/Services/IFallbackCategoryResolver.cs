using Fin.Domain.Enums;

namespace Fin.Application.Interfaces.Services;

public interface IFallbackCategoryResolver
{
    Task<string?> ResolveFallbackCategoryIdAsync(
        string userId,
        string? preferredCategoryId = null,
        TransactionNature? nature = null,
        CancellationToken ct = default);
}
