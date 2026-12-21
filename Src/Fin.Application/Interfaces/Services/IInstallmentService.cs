using Fin.Application.DTOs;

namespace Fin.Application.Interfaces.Services;

public interface IInstallmentService
{
    Task<IReadOnlyList<InstallmentPlanResponse>> ListAsync(
        string userId,
        string? status = "active",
        string? competence = null,
        CancellationToken ct = default);
    Task<InstallmentPlanResponse?> CreateAsync(CreateInstallmentPlanRequest request, string userId, CancellationToken ct = default);
    Task<bool> DeleteAsync(string id, string userId, CancellationToken ct = default);
}
