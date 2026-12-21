using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories;

public interface ITagRepository
{
    Task<IReadOnlyList<Tag>> GetByUserIdAsync(string userId, string? normalizedSearch = null, CancellationToken ct = default);
    Task<Tag?> GetByIdAsync(string id, string userId, bool asNoTracking = false, CancellationToken ct = default);
    Task<Tag?> GetByNormalizedNameAsync(string userId, string normalizedName, CancellationToken ct = default);
    Task<IReadOnlyList<Tag>> GetByIdsAsync(string userId, IEnumerable<string> ids, CancellationToken ct = default);
    Task<bool> AddAsync(Tag tag, CancellationToken ct = default);
    Task<bool> UpdateAsync(Tag tag, CancellationToken ct = default);
    Task<bool> DeleteAsync(Tag tag, CancellationToken ct = default);
}
