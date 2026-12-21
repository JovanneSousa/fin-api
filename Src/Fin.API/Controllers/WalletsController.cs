using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/wallets")]
[Authorize]
public class WalletsController : MainController
{
    private readonly IWalletService _walletService;

    public WalletsController(
        IWalletService walletService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _walletService = walletService;
    }

    [HttpGet]
    [ClaimsAuthorize("FIN:CAR_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<WalletResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WalletResponse>>> GetAll(CancellationToken ct)
        => CustomResponse(await _walletService.GetActiveWalletsAsync(UsuarioId, ct));

    [HttpGet("resolve")]
    [ClaimsAuthorize("FIN:CAR_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<WalletResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WalletResponse>>> Resolve([FromQuery] string? q, CancellationToken ct)
        => CustomResponse(await _walletService.ResolveAsync(UsuarioId, q ?? string.Empty, ct));
}
