using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/invoices")]
[Authorize]
public class InvoicesController : MainController
{
    private readonly IInvoiceService _invoiceService;

    public InvoicesController(
        IInvoiceService invoiceService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> GetById(string id, CancellationToken ct)
        => CustomResponse(await _invoiceService.GetByIdAsync(id, UsuarioId, ct));

    [HttpGet("card/{cardId}/competence/{competence}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> GetByCardAndCompetence(string cardId, string competence, CancellationToken ct)
        => CustomResponse(await _invoiceService.GetByCardAndCompetenceAsync(cardId, UsuarioId, competence, ct));

    [HttpPost("{id}/pay")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> Pay(string id, [FromBody] PayInvoiceRequest request, CancellationToken ct)
        => CustomResponse(await _invoiceService.PayAsync(id, request, UsuarioId, ct));

    [HttpPut("{id}/payments/{paymentId}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> UpdatePayment(
        string id,
        string paymentId,
        [FromBody] UpdateInvoicePaymentRequest request,
        CancellationToken ct)
        => CustomResponse(await _invoiceService.UpdatePaymentAsync(id, paymentId, request, UsuarioId, ct));

    [HttpDelete("{id}/payments/{paymentId}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> CancelPayment(string id, string paymentId, CancellationToken ct)
        => CustomResponse(await _invoiceService.CancelPaymentAsync(id, paymentId, UsuarioId, ct));

    [HttpPost("{id}/carry-over")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> CarryOver(string id, CancellationToken ct)
        => CustomResponse(await _invoiceService.CarryOverRemainingBalanceAsync(id, UsuarioId, ct));

    [HttpPost("{id}/refund")]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> ApplyRefund(string id, [FromBody] InvoiceRefundRequest request, CancellationToken ct)
        => CustomResponse(await _invoiceService.ApplyRefundAsync(id, request, UsuarioId, ct));

    [HttpPost("{id}/anticipate")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> Anticipate(string id, [FromBody] AnticipateInstallmentsRequest request, CancellationToken ct)
        => CustomResponse(await _invoiceService.AnticipateInstallmentsAsync(id, request, UsuarioId, ct));
}
