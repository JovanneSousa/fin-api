using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/transactions")]
[Authorize]
public class TransactionsController : MainController
{
    private readonly ITransacaoService _transacaoService;

    public TransactionsController(
        ITransacaoService service,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _transacaoService = service;
    }

    [HttpGet("balance")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<decimal>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<decimal>> GetBalance()
        => CustomResponse(await _transacaoService.GetSaldoTotalAsync(UsuarioId));

    [HttpGet("balance-summary")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<BalanceSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BalanceSummaryResponse>> GetBalanceSummary([FromQuery] string? walletId = null)
        => CustomResponse(await _transacaoService.GetBalanceSummaryAsync(UsuarioId, walletId));

    [HttpGet]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<PagedResultDTO<TransactionResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResultDTO<TransactionResponse>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? walletId = null)
    {
        var paged = await _transacaoService.ListTransactionsAsync(UsuarioId, page, pageSize, walletId);
        return CustomResponse(TransactionResponse.FromLegacyPaged(paged));
    }

    [HttpGet("period")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IEnumerable<TransactionResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<TransactionResponse>>> ListByPeriod(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] string? walletId = null)
    {
        var items = await _transacaoService.ListTransactionsByPeriodAsync(UsuarioId, startDate, endDate, walletId);
        return CustomResponse(TransactionResponse.FromLegacyList(items));
    }

    [HttpGet("monthly-summary")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IEnumerable<MonthlyBalanceResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<MonthlyBalanceResponse>>> GetMonthlySummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var summary = await _transacaoService.GetValuesByMonth(UsuarioId, startDate, endDate);
        return CustomResponse(MonthlyBalanceResponse.FromLegacyList(summary));
    }

    [HttpPost]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransactionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionResponse>> Create(
        [FromBody] CreateTransactionV2Request request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
    {
        var created = await _transacaoService.CreateTransactionAsync(request.ToLegacyRequest(), UsuarioId, idempotencyKey);
        return CustomResponse(TransactionResponse.FromLegacy(created));
    }

    [HttpPatch("{id}/settle")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransactionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionResponse>> Settle(string id)
    {
        var settled = await _transacaoService.SettleTransactionAsync(id, UsuarioId);
        return CustomResponse(TransactionResponse.FromLegacy(settled));
    }

    [HttpPost("refund")]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransactionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionResponse>> CreateRefund(
        [FromBody] CreateRefundRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
    {
        var refund = await _transacaoService.CreateRefundAsync(request, UsuarioId, idempotencyKey);
        return CustomResponse(TransactionResponse.FromLegacy(refund));
    }

    [HttpDelete("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Delete(string id)
        => CustomResponse(await _transacaoService.DeleteTransactionAsync(id, UsuarioId));

    [HttpGet("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransactionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionResponse>> GetById(string id)
    {
        var transaction = await _transacaoService.GetTransactionAsync(id, UsuarioId);
        return CustomResponse(TransactionResponse.FromLegacy(transaction));
    }

    [HttpPut("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<TransactionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TransactionResponse>> Update(string id, [FromBody] UpdateTransactionRequest request)
    {
        var updated = await _transacaoService.UpdateTransactionAsync(id, request.ToLegacyDto(id), UsuarioId);
        return CustomResponse(TransactionResponse.FromLegacy(updated));
    }
}
