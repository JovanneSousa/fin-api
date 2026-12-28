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
    private readonly IWalletReserveService _walletReserveService;

    public WalletsController(
        IWalletService walletService,
        IWalletReserveService walletReserveService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _walletService = walletService;
        _walletReserveService = walletReserveService;
    }

    [HttpGet]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<WalletResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WalletResponse>>> GetAll([FromQuery] bool includeInactive = false, CancellationToken ct = default)
        => CustomResponse(await _walletService.GetWalletsAsync(UsuarioId, includeInactive, ct));

    [HttpGet("resolve")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<WalletResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WalletResponse>>> Resolve([FromQuery] string? q, CancellationToken ct = default)
        => CustomResponse(await _walletService.ResolveAsync(UsuarioId, q ?? string.Empty, ct));

    [HttpGet("{id}")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> GetById(string id, CancellationToken ct = default)
        => CustomResponse(await _walletService.GetByIdAsync(id, UsuarioId, ct));

    [HttpPost]
    [ClaimsAuthorize("FIN:TRN_CRIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> Create([FromBody] CreateWalletRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletService.CreateAsync(request, UsuarioId, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> Update(string id, [FromBody] UpdateWalletRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletService.UpdateAsync(id, request, UsuarioId, ct));

    [HttpPost("{id}/set-default")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletResponse>> SetDefault(string id, CancellationToken ct = default)
        => CustomResponse(await _walletService.SetDefaultAsync(id, UsuarioId, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize("FIN:TRN_EXCLUIR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Archive(string id, CancellationToken ct = default)
        => CustomResponse(await _walletService.ArchiveAsync(id, UsuarioId, ct));

    [HttpPost("transfer")]
    [ClaimsAuthorize("FIN:TRN_CRIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransferBetweenWalletsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransferBetweenWalletsResponse>> Transfer([FromBody] TransferBetweenWalletsRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletService.TransferAsync(request, UsuarioId, ct));

    [HttpPost("{id}/adjust-balance")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<AdjustWalletBalanceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdjustWalletBalanceResponse>> AdjustBalance(string id, [FromBody] AdjustWalletBalanceRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletService.AdjustBalanceAsync(id, request, UsuarioId, ct));

    [HttpPost("{id}/reserves")]
    [ClaimsAuthorize("FIN:TRN_CRIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletReserveResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletReserveResponse>> CreateReserve(string id, [FromBody] CreateWalletReserveRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletReserveService.CreateReserveAsync(id, request, UsuarioId, ct));

    [HttpPut("{id}/reserves/{reserveId}")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletReserveResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletReserveResponse>> UpdateReserve(string id, string reserveId, [FromBody] UpdateWalletReserveRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletReserveService.UpdateReserveAsync(id, reserveId, request, UsuarioId, ct));

    [HttpPost("{id}/reserves/{reserveId}/allocate")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletReserveResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletReserveResponse>> AllocateReserve(string id, string reserveId, [FromBody] WalletReserveMovementRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletReserveService.AllocateReserveAsync(id, reserveId, request, UsuarioId, ct));

    [HttpPost("{id}/reserves/{reserveId}/redeem")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<WalletReserveResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WalletReserveResponse>> RedeemReserve(string id, string reserveId, [FromBody] WalletReserveMovementRequest request, CancellationToken ct = default)
        => CustomResponse(await _walletReserveService.RedeemReserveAsync(id, reserveId, request, UsuarioId, ct));

    [HttpDelete("{id}/reserves/{reserveId}")]
    [ClaimsAuthorize("FIN:TRN_EXCLUIR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> DeleteReserve(string id, string reserveId, CancellationToken ct = default)
        => CustomResponse(await _walletReserveService.DeleteReserveAsync(id, reserveId, UsuarioId, ct));
}
