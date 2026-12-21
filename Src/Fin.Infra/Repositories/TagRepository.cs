using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class TagRepository : BaseRepository, ITagRepository
{
    public TagRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Tag>> GetByUserIdAsync(string userId, string? normalizedSearch = null, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.Tags
                .AsNoTracking()
                .Include(t => t.Cor)
                .Where(t => t.UserId == userId);

            if (!string.IsNullOrWhiteSpace(normalizedSearch))
                query = query.Where(t => t.NormalizedName.Contains(normalizedSearch));

            return await query.OrderBy(t => t.Name).ToListAsync(ct);
        });

    public async Task<Tag?> GetByIdAsync(string id, string userId, bool asNoTracking = false, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            IQueryable<Tag> query = _context.Tags.Include(t => t.Cor);
            if (asNoTracking) query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);
        });

    public async Task<Tag?> GetByNormalizedNameAsync(string userId, string normalizedName, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Tags
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.UserId == userId && t.NormalizedName == normalizedName, ct));

    public async Task<IReadOnlyList<Tag>> GetByIdsAsync(string userId, IEnumerable<string> ids, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var idList = ids.Distinct().ToList();
            if (idList.Count == 0)
                return (IReadOnlyList<Tag>)Array.Empty<Tag>();

            return await _context.Tags
                .AsNoTracking()
                .Where(t => t.UserId == userId && idList.Contains(t.Id))
                .ToListAsync(ct);
        });

    public async Task<bool> AddAsync(Tag tag, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Tags.Add(tag);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> UpdateAsync(Tag tag, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Tags.Update(tag);
            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<bool> DeleteAsync(Tag tag, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            _context.Tags.Remove(tag);
            await _context.SaveChangesAsync(ct);
            return true;
        });
}
