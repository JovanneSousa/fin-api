using Fin.Application.DTOs;
using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Repositories
{
    public interface ICategoriaRepository
    {
        // Categorias
        Task<Categoria> GetByIdAsync(string id, string userId, bool asNoTracking = false);
        Task<Categoria?> GetSystemCategoryByNameAsync(string name, CancellationToken ct = default);
        Task<Categoria> GetCategoryByNameAndUserIdAsync(string userId, string categoryName, TransacaoType categoryType);
        Task<IEnumerable<CategoriaDTO>> GetAllAsync(string userId);
        Task<Categoria> AddAsync(Categoria categoria);
        Task<bool> UpdateAsync(Categoria categoria);
        Task<bool> DeleteAsync(Categoria categoria);
        Task<bool> IsCategoryHiddenAsync(string userId, string name);
        Task ShowHiddenCategory(string userId, Categoria categoria);
        Task<bool> HiddenCategory(string userId, string categoriaId);


        // Icones
        Task<IList<IconDTO>> GetAllIconsAsync();
        Task<IconeCategoriaUsuario> GetIconsByUsuarioAsync(string usuarioId, string categoriaId);
        Task<bool> DeleteIconCategoriaUsuario(IconeCategoriaUsuario iconeCategoriaUsuario);
        Task<bool> SalvaIconePersonalizado(IconeCategoriaUsuario iconeCategoriaUsuario);
        Task<bool> UpsertIconePersonalizadoAsync(string usuarioId, string categoriaId, string iconId);
        Task<bool> RemoverIconePersonalizadoAsync(string usuarioId, string categoriaId);


        // Cores
        Task<IList<CorDTO>> GetAllCorAsync();
        Task<CorCategoriaUsuario> GetCorByUsuarioAsync(string usuarioId, string categoriaId);
        Task<bool> DeleteCorPersonalizadaAsync(CorCategoriaUsuario corCategoriaUsuario);
        Task<bool> SalvaCorPersonalizadaAsync(CorCategoriaUsuario corCategoriaUsuario);
        Task<bool> UpsertCorPersonalizadaAsync(string usuarioId, string categoriaId, string corId);
        Task<bool> RemoverCorPersonalizadaAsync(string usuarioId, string categoriaId);

        // Alocação 50/30/20 (Override por usuário em categorias padrão)
        Task<bool> UpsertAllocationBucketAsync(string usuarioId, string categoriaId, AllocationBucket bucket);
        Task<bool> RemoveAllocationBucketAsync(string usuarioId, string categoriaId);
    }
}
