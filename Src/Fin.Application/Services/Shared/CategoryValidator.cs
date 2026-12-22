using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services.Shared;

public class CategoryValidator : BaseService, ICategoryValidator
{
    private readonly ICategoriaRepository _categoriaRepository;

    public CategoryValidator(
        ICategoriaRepository categoriaRepository,
        INotificador notificador,
        ILogger<CategoryValidator>? logger = null)
        : base(notificador, logger)
    {
        _categoriaRepository = categoriaRepository;
    }

    public async Task<Categoria?> ValidateAsync(
        string categoryId,
        string userId,
        TransacaoType expectedType,
        string? currentCategoryId = null,
        CancellationToken ct = default)
    {
        var categoria = await ExecuteAsync(async () =>
            await _categoriaRepository.GetByIdAsync(categoryId, userId));

        if (categoria is null)
        {
            if (!_notificador.TemNotificacao())
                RetornaErroProcessamento<Categoria>("Categoria não encontrada!");
            return null;
        }

        if (!categoria.IsDefault && categoria.UserId != userId)
            return RetornaErroProcessamento<Categoria>("Você não tem permissão para utilizar esta categoria.");

        if (categoria.Type != expectedType)
            return RetornaErroProcessamento<Categoria>("O tipo da categoria não é compatível com o tipo da transação.");

        if (currentCategoryId != categoria.Id)
        {
            var oculta = await ExecuteAsync(async () =>
                await _categoriaRepository.IsCategoryHiddenAsync(userId, categoria.Id));

            if (oculta)
                return RetornaErroProcessamento<Categoria>("A categoria selecionada está oculta. Escolha uma categoria ativa.");
        }

        return categoria;
    }
}
