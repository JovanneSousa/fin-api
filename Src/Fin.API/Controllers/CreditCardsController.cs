using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/cards")]
[Authorize]
public class CreditCardsController : MainController
{
    private readonly ICreditCardService _cardService;

    public CreditCardsController(
        ICreditCardService cardService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _cardService = cardService;
    }

    [HttpGet]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<CreditCardResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CreditCardResponse>>> GetAll(CancellationToken ct)
        => CustomResponse(await _cardService.ListAsync(UsuarioId, ct));

    [HttpGet("resolve")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<CreditCardResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CreditCardResponse>>> Resolve([FromQuery] string? q, CancellationToken ct)
        => CustomResponse(await _cardService.ResolveAsync(UsuarioId, q ?? string.Empty, ct));

    [HttpGet("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CreditCardResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreditCardResponse>> GetById(string id, CancellationToken ct)
        => CustomResponse(await _cardService.GetByIdAsync(id, UsuarioId, ct));

    [HttpGet("{id}/invoices/timeline")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<InvoiceTimelineItemResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InvoiceTimelineItemResponse>>> GetTimeline(string id, CancellationToken ct)
        => CustomResponse(await _cardService.GetTimelineAsync(id, UsuarioId, ct));

    [HttpPost]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CreditCardResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreditCardResponse>> Create([FromBody] CreateCreditCardRequest request, CancellationToken ct)
        => CustomResponse(await _cardService.CreateAsync(request, UsuarioId, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CreditCardResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreditCardResponse>> Update(string id, [FromBody] UpdateCreditCardRequest request, CancellationToken ct)
        => CustomResponse(await _cardService.UpdateAsync(id, request, UsuarioId, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Archive(string id, CancellationToken ct)
        => CustomResponse(await _cardService.ArchiveAsync(id, UsuarioId, ct));
}
