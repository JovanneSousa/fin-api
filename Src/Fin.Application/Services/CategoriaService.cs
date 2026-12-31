using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services
{
    public class CategoriaService : BaseService, ICategoriaService
    {
        private const string IconesCacheKey = "fin:catalogo:icones";
        private const string CoresCacheKey = "fin:catalogo:cores";
        private static readonly TimeSpan CatalogoCacheDuration = TimeSpan.FromHours(1);

        private const string AllocationBucketOnlyExpenseMessage =
            "A classificação de balde de alocação (50/30/20) só pode ser aplicada a categorias de despesa.";

        private readonly ICategoriaRepository _repository;
        private readonly ITransacaoRepository _transacaoRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly IMemoryCache _cache;

        public CategoriaService(
            ICategoriaRepository repository,
            ITransacaoRepository transacaoRepository,
            IUnitOfWork unitOfWork,
            INotificador notificador,
            IMapper mapper,
            IMemoryCache cache = null,
            ILogger<CategoriaService> logger = null
            ) : base(notificador, logger)
        {
            _repository = repository;
            _transacaoRepository = transacaoRepository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _cache = cache;
        }

        public async Task<IEnumerable<CategoriaDTO>> ListCategoriasAsync(string userId)
        {
            var categories = await ExecuteAsync(
                    async () => await _repository.GetAllAsync(userId));

            return categories ?? new List<CategoriaDTO>();
        }

        public async Task<CategoriaDTO> CreateCategoriaAsync(string userId, CategoriaDTO categoria)
        {
            if (!ValidarAllocationBucket<CategoriaDTO>(categoria.Type, categoria.AllocationBucket))
                return null;

            var category = await ExecuteAsync(
                    async () => await _repository.GetCategoryByNameAndUserIdAsync(userId, categoria.Name, categoria.Type));

            if (category is null)
                return await BuildCategory(userId, categoria);

            var isHidden = await ExecuteAsync(
                async () => await _repository.IsCategoryHiddenAsync(userId, category.Id)
                );
            if (!isHidden)
            {
                _logger.LogWarning("Tentativa de criar categoria duplicada [Tipo: {Tipo}] para o usuário {UserId}", categoria.Type, userId);
                return RetornaErroProcessamento<CategoriaDTO>("Categoria já existe para este usuário.");
            }

            return await ShowHiddenCategory(userId, category);
        }

        private async Task<CategoriaDTO> ShowHiddenCategory(string userId, Categoria category)
        {
            await ExecuteAsync(
                async () => await _repository.ShowHiddenCategory(userId, category)
                );

            _logger.LogInformation("Categoria padrão reativada {CategoriaId} para o usuário {UserId}", category.Id, userId);

            var hydrated = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(category.Id, userId)
                );

            return CategoriaDTO.ToDto(hydrated ?? category);
        }

        private async Task<CategoriaDTO> BuildCategory(string userId, CategoriaDTO categoria)
        {
            categoria.UserId = userId;
            var created = await ExecuteAsync(
                async () => await _repository.AddAsync(categoria.ToDomain())
                );

            if (created == null)
            {
                _logger.LogError("Falha ao criar categoria [Tipo: {Tipo}] para o usuário {UserId}", categoria.Type, userId);
                return RetornaErroProcessamento<CategoriaDTO>("Ocorreu um erro ao criar categoria");
            }

            _logger.LogInformation("Categoria criada {CategoriaId} para o usuário {UserId} [Tipo: {Tipo}]", created.Id, userId, created.Type);

            var hydrated = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(created.Id, userId)
                );

            return CategoriaDTO.ToDto(hydrated ?? created);
        }

        public async Task<bool> DeleteCategoriaAsync(string userId, string categoriaId)
        {
            var categoria = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(categoriaId, userId)
                );

            if (categoria == null)
            {
                _logger.LogWarning("Tentativa de excluir categoria inexistente {CategoriaId} pelo usuário {UserId}", categoriaId, userId);
                return RetornaErroProcessamento<bool>("Categoria não encontrada!");
            }

            if (categoria.UserId != userId && categoria.UserId != null)
            {
                _logger.LogWarning("Tentativa não autorizada de excluir categoria {CategoriaId} pelo usuário {UserId}", categoriaId, userId);
                return RetornaErroProcessamento<bool>("Você não tem permissão para deletar esta categoria.");
            }

            var transactionExists = await ExecuteAsync(
                async () => await _transacaoRepository.TransactionsExistsByCategoryAsync(userId, categoriaId));

            if (transactionExists)
            {
                _logger.LogWarning("Exclusão da categoria {CategoriaId} bloqueada por possuir transações associadas [UserId: {UserId}]", categoriaId, userId);
                return RetornaErroProcessamento<bool>("Não é possível deletar uma categoria associada a transações.");
            }

            var result = await ExecuteAsync(
                async () => categoria.IsDefault ?
                    await _repository.HiddenCategory(userId, categoria.Id) :
                    await _repository.DeleteAsync(categoria)
                );

            if (result)
            {
                _logger.LogInformation(
                    "Categoria {Acao} {CategoriaId} para o usuário {UserId} [IsDefault: {IsDefault}]",
                    categoria.IsDefault ? "ocultada" : "excluída",
                    categoria.Id,
                    userId,
                    categoria.IsDefault);
            }

            return result;
        }

        public async Task<IEnumerable<IconDTO>> ListarIconesAsync()
        {
            if (_cache is not null && _cache.TryGetValue(IconesCacheKey, out IList<IconDTO> cachedIcons) && cachedIcons is not null)
                return cachedIcons;

            var icons = await ExecuteAsync(
                async () => await _repository.GetAllIconsAsync()
                );

            if (_cache is not null && !_notificador.TemNotificacao() && icons is { Count: > 0 })
                _cache.Set(IconesCacheKey, icons, CatalogoCacheDuration);

            return icons ?? new List<IconDTO>();
        }

        public async Task<IEnumerable<CorDTO>> ListarCoresAsync()
        {
            if (_cache is not null && _cache.TryGetValue(CoresCacheKey, out IList<CorDTO> cachedCores) && cachedCores is not null)
                return cachedCores;

            var cores = await ExecuteAsync(
                async () => await _repository.GetAllCorAsync()
                );

            if (_cache is not null && !_notificador.TemNotificacao() && cores is { Count: > 0 })
                _cache.Set(CoresCacheKey, cores, CatalogoCacheDuration);

            return cores ?? new List<CorDTO>();
        }

        public async Task<CategoriaDTO> ObterCategoriaId(string id, string userId)
        {
            var categoria = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(id, userId, asNoTracking: true)
                );

            if (categoria == null)
            {
                _logger.LogWarning("Categoria {CategoriaId} não encontrada para o usuário {UserId}", id, userId);
                return RetornaErroProcessamento<CategoriaDTO>("Categoria não encontrada!");
            }

            if (!categoria.IsDefault && categoria.UserId != userId)
            {
                _logger.LogWarning("Acesso negado à categoria {CategoriaId} para o usuário {UserId}", id, userId);
                return RetornaErroProcessamento<CategoriaDTO>("Você não tem acesso a essa categoria!");
            }

            return CategoriaDTO.ToDto(categoria);
        }

        public async Task<CategoriaDTO> AtualizarCategoria(CategoriaUpdateDTO categoriaDTO, string userId, string categoriaId)
        {
            var categoria = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(categoriaId, userId)
                );

            if (categoria == null)
            {
                _logger.LogWarning("Tentativa de atualizar categoria inexistente {CategoriaId} pelo usuário {UserId}", categoriaId, userId);
                return RetornaErroProcessamento<CategoriaDTO>("Categoria não encontrada!");
            }

            var atualizado = categoria.IsDefault
                ? await AtualizarCategoriaPadraoAsync(categoria, categoriaDTO, userId, categoriaId)
                : await AtualizarCategoriaPersonalizadaAsync(categoria, categoriaDTO, userId, categoriaId);

            if (!atualizado)
                return null;

            _logger.LogInformation("Categoria atualizada {CategoriaId} para o usuário {UserId} [IsDefault: {IsDefault}]", categoria.Id, userId, categoria.IsDefault);

            var atualizada = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(categoriaId, userId)
                );

            return CategoriaDTO.ToDto(atualizada ?? categoria);
        }

        private async Task<bool> AtualizarCategoriaPadraoAsync(
            Categoria categoria,
            CategoriaUpdateDTO categoriaDTO,
            string userId,
            string categoriaId)
        {
            if (TentouAlterarNomeOuTipoPadrao(categoria, categoriaDTO))
            {
                _logger.LogWarning("Tentativa inválida de alterar nome/tipo da categoria padrão {CategoriaId} pelo usuário {UserId}", categoriaId, userId);
                RetornaErroProcessamento<CategoriaDTO>("Não é possivel atualizar o nome ou tipo de uma categoria padrão!");
                return false;
            }

            return await ExecuteAsync(() =>
                _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    if (!string.IsNullOrWhiteSpace(categoriaDTO.IconId))
                    {
                        var iconResult = categoriaDTO.IconId == categoria.IconId
                            ? await ExecuteAsync(() => _repository.RemoverIconePersonalizadoAsync(userId, categoria.Id))
                            : categoria.Icone?.Id == categoriaDTO.IconId
                                || await ExecuteAsync(() => _repository.UpsertIconePersonalizadoAsync(userId, categoria.Id, categoriaDTO.IconId));

                        if (!iconResult)
                            return RetornaErroProcessamento<bool>("Houve um problema ao atualizar a categoria!");
                    }

                    var effectiveColorId = categoriaDTO.EffectiveColorId;
                    if (!string.IsNullOrWhiteSpace(effectiveColorId))
                    {
                        var corResult = effectiveColorId == categoria.CorId
                            ? await ExecuteAsync(() => _repository.RemoverCorPersonalizadaAsync(userId, categoria.Id))
                            : categoria.Cor?.Id == effectiveColorId
                                || await ExecuteAsync(() => _repository.UpsertCorPersonalizadaAsync(userId, categoria.Id, effectiveColorId));

                        if (!corResult)
                            return RetornaErroProcessamento<bool>("Houve um problema ao atualizar a categoria!");
                    }

                    if (categoriaDTO.ClearAllocationBucket || categoriaDTO.AllocationBucket.HasValue)
                    {
                        if (!ValidarAllocationBucket<bool>(categoria.Type, categoriaDTO.AllocationBucket))
                            return false;

                        var shouldRemoveOverride = categoriaDTO.ClearAllocationBucket
                            || (categoriaDTO.AllocationBucket.HasValue
                                && categoria.DefaultAllocationBucket == categoriaDTO.AllocationBucket.Value);

                        var bucketResult = shouldRemoveOverride
                            ? await ExecuteAsync(() => _repository.RemoveAllocationBucketAsync(userId, categoria.Id))
                            : await ExecuteAsync(() => _repository.UpsertAllocationBucketAsync(userId, categoria.Id, categoriaDTO.AllocationBucket!.Value));

                        if (!bucketResult)
                            return RetornaErroProcessamento<bool>("Houve um problema ao atualizar a categoria!");
                    }

                    return true;
                }));
        }

        private async Task<bool> AtualizarCategoriaPersonalizadaAsync(
            Categoria categoria,
            CategoriaUpdateDTO categoriaDTO,
            string userId,
            string categoriaId)
        {
            if (categoria.UserId != userId)
            {
                _logger.LogWarning("Tentativa não autorizada de atualizar categoria {CategoriaId} pelo usuário {UserId}", categoriaId, userId);
                RetornaErroProcessamento<CategoriaDTO>("Você não tem permissão para atualizar esta categoria.");
                return false;
            }

            var targetName = string.IsNullOrWhiteSpace(categoriaDTO.Name) ? categoria.Name : categoriaDTO.Name;
            var targetType = categoriaDTO.Type ?? categoria.Type;

            if (targetType != categoria.Type)
            {
                var hasTransactions = await ExecuteAsync(
                    async () => await _transacaoRepository.TransactionsExistsByCategoryAsync(userId, categoriaId));

                if (_notificador.TemNotificacao())
                    return false;

                if (hasTransactions)
                {
                    _logger.LogWarning("Alteração de tipo da categoria {CategoriaId} bloqueada por possuir transações associadas [UserId: {UserId}]", categoriaId, userId);
                    RetornaErroProcessamento<CategoriaDTO>("Não é possível alterar o tipo de uma categoria associada a transações.");
                    return false;
                }
            }

            if (!string.Equals(targetName, categoria.Name, StringComparison.OrdinalIgnoreCase) || targetType != categoria.Type)
            {
                var duplicada = await ExecuteAsync(
                    async () => await _repository.GetCategoryByNameAndUserIdAsync(userId, targetName, targetType));

                if (_notificador.TemNotificacao())
                    return false;

                if (duplicada is not null && duplicada.Id != categoria.Id)
                {
                    var isHidden = await ExecuteAsync(
                        async () => await _repository.IsCategoryHiddenAsync(userId, duplicada.Id));

                    if (!isHidden)
                    {
                        _logger.LogWarning("Atualização da categoria {CategoriaId} bloqueada por duplicidade [Tipo: {Tipo}, UserId: {UserId}]", categoriaId, targetType, userId);
                        RetornaErroProcessamento<CategoriaDTO>("Categoria já existe para este usuário.");
                        return false;
                    }
                }
            }

            var mapped = _mapper.Map(categoriaDTO, categoria);
            var effectiveColorId = categoriaDTO.EffectiveColorId;
            if (!string.IsNullOrWhiteSpace(effectiveColorId))
            {
                mapped.CorId = effectiveColorId;
            }
            if (categoriaDTO.ClearAllocationBucket)
            {
                mapped.DefaultAllocationBucket = null;
            }
            else if (categoriaDTO.AllocationBucket.HasValue)
            {
                if (!ValidarAllocationBucket<CategoriaDTO>(targetType, categoriaDTO.AllocationBucket))
                    return false;

                mapped.DefaultAllocationBucket = categoriaDTO.AllocationBucket.Value;
            }
            else if (targetType == TransacaoType.Renda)
            {
                mapped.DefaultAllocationBucket = null;
            }

            var result = await ExecuteAsync(
                async () => await _repository.UpdateAsync(mapped)
                );

            if (!result)
            {
                _logger.LogError("Falha ao atualizar categoria {CategoriaId} para o usuário {UserId}", categoriaId, userId);
                RetornaErroProcessamento<CategoriaDTO>("Houve um problema ao atualizar a categoria!");
                return false;
            }

            return true;
        }

        private bool ValidarAllocationBucket<T>(TransacaoType type, AllocationBucket? bucket)
        {
            if (bucket.HasValue && type == TransacaoType.Renda)
            {
                RetornaErroProcessamento<T>(AllocationBucketOnlyExpenseMessage);
                return false;
            }

            return true;
        }

        private static bool TentouAlterarNomeOuTipoPadrao(Categoria categoria, CategoriaUpdateDTO categoriaDTO)
            => (!string.IsNullOrWhiteSpace(categoriaDTO.Name) && categoriaDTO.Name != categoria.Name)
               || (categoriaDTO.Type.HasValue && categoriaDTO.Type.Value != categoria.Type);
    }
}
