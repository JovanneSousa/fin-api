using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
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
        TransactionNature? nature = null,
        CancellationToken ct = default)
    {
        var systemName = nature switch
        {
            TransactionNature.Transfer => Categoria.SystemTransferName,
            TransactionNature.InvoiceSettlement => Categoria.SystemInvoiceSettlementName,
            TransactionNature.BalanceAdjustment => Categoria.SystemBalanceAdjustmentName,
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(systemName))
        {
            var systemCategory = await ExecuteAsync(() =>
                _categoriaRepository.GetSystemCategoryByNameAsync(systemName, ct));
            if (systemCategory is not null)
                return systemCategory.Id;
        }

        if (!string.IsNullOrWhiteSpace(preferredCategoryId))
            return preferredCategoryId;

        var categories = await ExecuteAsync(async () => await _categoriaRepository.GetAllAsync(userId));
        return categories?.FirstOrDefault(c => c.Type == TransacaoType.Despesa)?.Id
               ?? categories?.FirstOrDefault()?.Id;
    }
}
