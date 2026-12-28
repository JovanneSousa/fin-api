namespace Fin.Application.Interfaces.Services;

public interface IFallbackCategoryResolver
{
    Task<string?> ResolveFallbackCategoryIdAsync(
        string userId,
        string? preferredCategoryId = null,
        CancellationToken ct = default);
}
