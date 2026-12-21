using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface ITagService
{
    Task<IReadOnlyList<TagResponse>> ListAsync(string userId, string? search = null, CancellationToken ct = default);
    Task<TagResponse?> CreateAsync(CreateTagRequest request, string userId, CancellationToken ct = default);
    Task<TagResponse?> UpdateAsync(string id, UpdateTagRequest request, string userId, CancellationToken ct = default);
    Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default);
}
