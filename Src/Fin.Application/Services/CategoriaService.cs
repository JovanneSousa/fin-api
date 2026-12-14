using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Models;

namespace Fin.Application.Services
{
    public class CategoriaService : BaseService, ICategoriaService
    {
        private readonly ICategoriaRepository _repository;
        private readonly ITransacaoRepository _transacaoRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public CategoriaService(
            ICategoriaRepository repository,
            ITransacaoRepository transacaoRepository,
            IUnitOfWork unitOfWork,
            INotificador notificador,
            IMapper mapper
            ) : base(notificador)
        {
            _repository = repository;
            _transacaoRepository = transacaoRepository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<IEnumerable<CategoriaDTO>> ListCategoriasAsync(string userId)
        {
            var categories = await ExecuteAsync(
                    async () => await _repository.GetAllAsync(userId));

            return categories ?? new List<CategoriaDTO>();
        }

        public async Task<CategoriaDTO> CreateCategoriaAsync(string userId, CategoriaDTO categoria)
        {
            var category = await ExecuteAsync(
                    async () => await _repository.GetCategoryByNameAndUserIdAsync(userId, categoria.Name, categoria.Type));

            if (category is null)
                return await BuildCategory(userId, categoria);

            var isHidden = await ExecuteAsync(
                async () => await _repository.IsCategoryHiddenAsync(userId, category.Id)
                );
            if (!isHidden)
                return RetornaErroProcessamento<CategoriaDTO>("Categoria já existe para este usuário.");

            return await ShowHiddenCategory(userId, category);
        }

        private async Task<CategoriaDTO> ShowHiddenCategory(string userId, Categoria category)
        {
            await ExecuteAsync(
                async () => await _repository.ShowHiddenCategory(userId, category)
                );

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
                return RetornaErroProcessamento<CategoriaDTO>("Ocorreu um erro ao criar categoria");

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
                return RetornaErroProcessamento<bool>("Categoria não encontrada!");

            if (categoria.UserId != userId && categoria.UserId != null)
                return RetornaErroProcessamento<bool>("Você não tem permissão para deletar esta categoria.");

            var transactionExists = await ExecuteAsync(
                async () => await _transacaoRepository.TransactionsExistsByCategoryAsync(userId, categoriaId));

            if (transactionExists)
                return RetornaErroProcessamento<bool>("Não é possível deletar uma categoria associada a transações.");

            return await ExecuteAsync(
                async () => categoria.IsDefault ?
                    await _repository.HiddenCategory(userId, categoria.Id) :
                    await _repository.DeleteAsync(categoria)
                );
        }

        public async Task<IEnumerable<IconDTO>> ListarIconesAsync()
        {
            var icons = await ExecuteAsync(
                async () => await _repository.GetAllIconsAsync()
                );

            return icons ?? new List<IconDTO>();
        }

        public async Task<IEnumerable<CorDTO>> ListarCoresAsync()
        {
            var cores = await ExecuteAsync(
                async () => await _repository.GetAllCorAsync()
                );

            return cores ?? new List<CorDTO>();
        }

        public async Task<CategoriaDTO> ObterCategoriaId(string id, string userId)
        {
            var categoria = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(id, userId)
                );

            if (categoria == null)
                return RetornaErroProcessamento<CategoriaDTO>("Categoria não encontrada!");

            if (!categoria.IsDefault && categoria.UserId != userId)
                return RetornaErroProcessamento<CategoriaDTO>("Você não tem acesso a essa categoria!");

            return CategoriaDTO.ToDto(categoria);
        }

        public async Task<CategoriaDTO> AtualizarCategoria(CategoriaUpdateDTO categoriaDTO, string userId, string categoriaId)
        {
            var categoria = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(categoriaId, userId)
                );

            if (categoria == null)
                return RetornaErroProcessamento<CategoriaDTO>("Categoria não encontrada!");

            if (categoria.IsDefault)
            {
                if (TentouAlterarNomeOuTipoPadrao(categoria, categoriaDTO))
                    return RetornaErroProcessamento<CategoriaDTO>("Não é possivel atualizar o nome ou tipo de uma categoria padrão!");

                var atualizado = await ExecuteAsync(() =>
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

                        if (!string.IsNullOrWhiteSpace(categoriaDTO.CorId))
                        {
                            var corResult = categoriaDTO.CorId == categoria.CorId
                                ? await ExecuteAsync(() => _repository.RemoverCorPersonalizadaAsync(userId, categoria.Id))
                                : categoria.Cor?.Id == categoriaDTO.CorId
                                    || await ExecuteAsync(() => _repository.UpsertCorPersonalizadaAsync(userId, categoria.Id, categoriaDTO.CorId));

                            if (!corResult)
                                return RetornaErroProcessamento<bool>("Houve um problema ao atualizar a categoria!");
                        }

                        return true;
                    }));

                if (!atualizado)
                    return null;
            }
            else
            {
                if (categoria.UserId != userId)
                    return RetornaErroProcessamento<CategoriaDTO>("Você não tem permissão para atualizar esta categoria.");

                var targetName = string.IsNullOrWhiteSpace(categoriaDTO.Name) ? categoria.Name : categoriaDTO.Name;
                var targetType = categoriaDTO.Type ?? categoria.Type;

                if (targetType != categoria.Type)
                {
                    var hasTransactions = await ExecuteAsync(
                        async () => await _transacaoRepository.TransactionsExistsByCategoryAsync(userId, categoriaId));

                    if (_notificador.TemNotificacao())
                        return null;

                    if (hasTransactions)
                        return RetornaErroProcessamento<CategoriaDTO>("Não é possível alterar o tipo de uma categoria associada a transações.");
                }

                if (!string.Equals(targetName, categoria.Name, StringComparison.OrdinalIgnoreCase) || targetType != categoria.Type)
                {
                    var duplicada = await ExecuteAsync(
                        async () => await _repository.GetCategoryByNameAndUserIdAsync(userId, targetName, targetType));

                    if (_notificador.TemNotificacao())
                        return null;

                    if (duplicada is not null && duplicada.Id != categoria.Id)
                    {
                        var isHidden = await ExecuteAsync(
                            async () => await _repository.IsCategoryHiddenAsync(userId, duplicada.Id));

                        if (!isHidden)
                            return RetornaErroProcessamento<CategoriaDTO>("Categoria já existe para este usuário.");
                    }
                }

                var result = await ExecuteAsync(
                    async () => await _repository.UpdateAsync(_mapper.Map(categoriaDTO, categoria))
                    );

                if (!result)
                    return RetornaErroProcessamento<CategoriaDTO>("Houve um problema ao atualizar a categoria!");
            }

            var atualizada = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(categoriaId, userId)
                );

            return CategoriaDTO.ToDto(atualizada ?? categoria);
        }

        private static bool TentouAlterarNomeOuTipoPadrao(Categoria categoria, CategoriaUpdateDTO categoriaDTO)
            => (!string.IsNullOrWhiteSpace(categoriaDTO.Name) && categoriaDTO.Name != categoria.Name)
               || (categoriaDTO.Type.HasValue && categoriaDTO.Type.Value != categoria.Type);
    }
}
