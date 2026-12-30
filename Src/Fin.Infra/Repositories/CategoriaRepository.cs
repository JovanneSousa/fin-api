using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories
{
    public class CategoriaRepository : BaseRepository, ICategoriaRepository
    {
        public CategoriaRepository(ApiDbContext context) : base(context)
        {
        }

        public async Task<Categoria> GetByIdAsync(string id, string userId, bool asNoTracking = false)
            => await ExecuteAsync(async () =>
            {
                IQueryable<Categoria> query = _context.Categories;

                if (asNoTracking)
                    query = query.AsNoTracking();

                return await query
                    .AsSplitQuery()
                    .Where(c => c.Id == id)
                    .Include(c => c.IconePadrao)
                    .Include(c => c.IconeCategoriaUsuario
                        .Where(c => c.UserId == userId))
                        .ThenInclude(c => c.Icone)
                    .Include(c => c.CorPadrao)
                    .Include(c => c.CorCategoriaUsuarios
                        .Where(c => c.UserId == userId))
                        .ThenInclude(c => c.Cor)
                    .Include(c => c.UserCategoryAllocations
                        .Where(a => a.UserId == userId))
                    .FirstOrDefaultAsync();
            });

        public async Task<Categoria?> GetSystemCategoryByNameAsync(string name, CancellationToken ct = default)
            => await ExecuteAsync(async () =>
                await _context.Categories
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.IsSystem && c.Name.ToLower() == name.ToLower(), ct));

        public async Task<IEnumerable<CategoriaDTO>> GetAllAsync(string userId)
            => await ExecuteAsync(
                async () => await _context.Categories
                                .AsNoTracking()
                                .AsSplitQuery()
                                .Where(c => !c.IsSystem && (c.UserId == userId || c.IsDefault) &&  
                                    !_context.UserHiddenCategories
                                        .Any(h => h.UserId == userId && h.CategoryId == c.Id))
                                .Include(c => c.IconePadrao)
                                .Include(c => c.IconeCategoriaUsuario
                                    .Where(c => c.UserId == userId))
                                    .ThenInclude(c => c.Icone)
                                .Include(c => c.CorPadrao)
                                .Include(c => c.CorCategoriaUsuarios
                                            .Where(c => c.UserId == userId))
                                            .ThenInclude(c => c.Cor)
                                .Include(c => c.UserCategoryAllocations
                                            .Where(a => a.UserId == userId))
                                .Select(c => CategoriaDTO.ToDto(c))
                                .ToListAsync());

        public async Task<Categoria> AddAsync(Categoria categoria)
            => await ExecuteAsync(async () =>
            {
                _context.Categories.Add(categoria);
                await SaveChangesAsync();
                return categoria;
            });

        public async Task<bool> UpdateAsync(Categoria categoria)
            => await ExecuteAsync(async () =>
            {
                _context.Categories.Update(categoria);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> DeleteAsync(Categoria categoria)
            => await ExecuteAsync(async () =>
            {
                _context.Categories.Remove(categoria);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> IsCategoryHiddenAsync(string userId, string categoryId)
            => await ExecuteAsync(async () 
                => await _context.UserHiddenCategories
                    .AnyAsync(uhc => uhc.UserId == userId && uhc.CategoryId == categoryId));

        public async Task<bool> HiddenCategory(string userId, string categoriaId)
            => await ExecuteAsync(async () =>
            {
                var hiddenCategory = new UserHiddenCategory { UserId = userId, CategoryId = categoriaId };
                await _context.UserHiddenCategories.AddAsync(hiddenCategory);
                await SaveChangesAsync();
                return true;
            });


        public async Task ShowHiddenCategory(string userId, Categoria categoria)
            => await ExecuteAsync(async () =>
            {
                var hidden = await _context.UserHiddenCategories
                    .FirstOrDefaultAsync(uhc => uhc.UserId == userId && uhc.CategoryId == categoria.Id);

                if (hidden is null)
                    return;

                _context.UserHiddenCategories.Remove(hidden);
                await SaveChangesAsync();
            });

        public async Task<IList<IconDTO>> GetAllIconsAsync()
            => await ExecuteAsync(
                async () => await _context.Icon
                                .AsNoTracking()
                                .OrderBy(i => i.Name)
                                .Select(i => IconDTO.ToDto(i))
                                .ToListAsync());

        public async Task<IList<CorDTO>> GetAllCorAsync()
            => await ExecuteAsync(
                async () => await _context.Cor
                                .AsNoTracking()
                                .Select(c => CorDTO.ToDto(c))
                                .ToListAsync());

        public async Task<IconeCategoriaUsuario> GetIconsByUsuarioAsync(string usuarioId, string categoriaId)
            => await ExecuteAsync(
                async () => await _context.IconeCategoriaUsuarios
                                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId));

        public async Task<bool> DeleteIconCategoriaUsuario(IconeCategoriaUsuario iconeCategoriaUsuario)
            => await ExecuteAsync(async () =>
            {
                _context.Remove(iconeCategoriaUsuario);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> SalvaIconePersonalizado(IconeCategoriaUsuario iconeCategoriaUsuario)
            => await ExecuteAsync(async () =>
            {
                await _context.IconeCategoriaUsuarios.AddAsync(iconeCategoriaUsuario);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> UpsertIconePersonalizadoAsync(string usuarioId, string categoriaId, string iconId)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.IconeCategoriaUsuarios
                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId);

                if (existente is null)
                {
                    await _context.IconeCategoriaUsuarios.AddAsync(new IconeCategoriaUsuario
                    {
                        UserId = usuarioId,
                        CategoriaId = categoriaId,
                        IconId = iconId
                    });
                }
                else if (existente.IconId != iconId)
                {
                    existente.IconId = iconId;
                }

                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> RemoverIconePersonalizadoAsync(string usuarioId, string categoriaId)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.IconeCategoriaUsuarios
                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId);

                if (existente is null)
                    return true;

                _context.IconeCategoriaUsuarios.Remove(existente);
                await SaveChangesAsync();
                return true;
            });

        public async Task<CorCategoriaUsuario> GetCorByUsuarioAsync(string usuarioId, string categoriaId)
            => await ExecuteAsync(
                async () => await _context.CorCategoriaUsuarios
                                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId));

        public async Task<bool> DeleteCorPersonalizadaAsync(CorCategoriaUsuario corCategoriaUsuario)
            => await ExecuteAsync(async () =>
            {
                _context.Remove(corCategoriaUsuario);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> SalvaCorPersonalizadaAsync(CorCategoriaUsuario corCategoriaUsuario)
            => await ExecuteAsync(async () =>
            {
                await _context.CorCategoriaUsuarios.AddAsync(corCategoriaUsuario);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> UpsertCorPersonalizadaAsync(string usuarioId, string categoriaId, string corId)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.CorCategoriaUsuarios
                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId);

                if (existente is null)
                {
                    await _context.CorCategoriaUsuarios.AddAsync(new CorCategoriaUsuario
                    {
                        UserId = usuarioId,
                        CategoriaId = categoriaId,
                        CorId = corId
                    });
                }
                else if (existente.CorId != corId)
                {
                    existente.CorId = corId;
                }

                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> RemoverCorPersonalizadaAsync(string usuarioId, string categoriaId)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.CorCategoriaUsuarios
                    .FirstOrDefaultAsync(c => c.UserId == usuarioId && c.CategoriaId == categoriaId);

                if (existente is null)
                    return true;

                _context.CorCategoriaUsuarios.Remove(existente);
                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> UpsertAllocationBucketAsync(string usuarioId, string categoriaId, AllocationBucket bucket)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.UserCategoryAllocations
                    .FirstOrDefaultAsync(a => a.UserId == usuarioId && a.CategoryId == categoriaId);

                if (existente is null)
                {
                    await _context.UserCategoryAllocations.AddAsync(new UserCategoryAllocation
                    {
                        UserId = usuarioId,
                        CategoryId = categoriaId,
                        Bucket = bucket,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
                else if (existente.Bucket != bucket)
                {
                    existente.Bucket = bucket;
                    existente.UpdatedAt = DateTime.UtcNow;
                }

                await SaveChangesAsync();
                return true;
            });

        public async Task<bool> RemoveAllocationBucketAsync(string usuarioId, string categoriaId)
            => await ExecuteAsync(async () =>
            {
                var existente = await _context.UserCategoryAllocations
                    .FirstOrDefaultAsync(a => a.UserId == usuarioId && a.CategoryId == categoriaId);

                if (existente is null)
                    return true;

                _context.UserCategoryAllocations.Remove(existente);
                await SaveChangesAsync();
                return true;
            });

        public async Task<Categoria> GetCategoryByNameAndUserIdAsync(string userId, string categoryName, TransacaoType categoryType)
            => await ExecuteAsync(async () =>
                await _context.Categories
                    .FirstOrDefaultAsync(c => 
                        (c.UserId == userId || c.IsDefault) &&
                        c.Name.ToLower() == categoryName.ToLower() &&
                        c.Type == categoryType));
    }
}
