namespace Fin.Application.Interfaces.Services;

public interface IWalletResolver
{
    Task<string?> ResolveActiveWalletIdAsync(
        string? requestedWalletId,
        string userId,
        bool requireResult = false,
        CancellationToken ct = default);
}
