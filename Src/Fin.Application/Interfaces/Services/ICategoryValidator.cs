using Fin.Domain.Enums;
using Fin.Domain.Models;

namespace Fin.Application.Interfaces.Services;

public interface ICategoryValidator
{
    Task<Categoria?> ValidateAsync(
        string categoryId,
        string userId,
        TransacaoType expectedType,
        string? currentCategoryId = null,
        CancellationToken ct = default);
}
