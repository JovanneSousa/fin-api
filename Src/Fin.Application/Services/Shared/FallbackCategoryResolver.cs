using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services.Shared;

public class FallbackCategoryResolver : BaseService, IFallbackCategoryResolver
{
    private readonly ICategoriaRepository _categoriaRepository;

    public FallbackCategoryResolver(
        ICategoriaRepository categoriaRepository,
        INotificador notificador,
        ILogger<FallbackCategoryResolver>? logger = null)
        : base(notificador, logger)
    {
        _categoriaRepository = categoriaRepository;
    }

    public async Task<string?> ResolveFallbackCategoryIdAsync(
        string userId,
        string? preferredCategoryId = null,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(preferredCategoryId))
            return preferredCategoryId;

        var categories = await ExecuteAsync(async () => await _categoriaRepository.GetAllAsync(userId));
        return categories?.FirstOrDefault(c => c.Type == TransacaoType.Despesa)?.Id
               ?? categories?.FirstOrDefault()?.Id;
    }
}
