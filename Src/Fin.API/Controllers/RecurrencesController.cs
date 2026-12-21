using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/recurrences")]
[Authorize]
public class RecurrencesController : MainController
{
    private readonly IRecurrenceService _recurrenceService;

    public RecurrencesController(
        IRecurrenceService recurrenceService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _recurrenceService = recurrenceService;
    }

    [HttpGet]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<RecurrenceRuleResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecurrenceRuleResponse>>> GetAll(CancellationToken ct)
        => CustomResponse(await _recurrenceService.ListAsync(UsuarioId, ct));

    [HttpGet("subscriptions-summary")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<SubscriptionsSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<SubscriptionsSummaryResponse>> GetSubscriptionsSummary(CancellationToken ct)
        => CustomResponse(await _recurrenceService.GetSubscriptionsSummaryAsync(UsuarioId, ct));

    [HttpGet("projection")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<RecurrenceProjectionItemResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RecurrenceProjectionItemResponse>>> GetProjection(
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        CancellationToken ct)
        => CustomResponse(await _recurrenceService.GetProjectionAsync(UsuarioId, startDate, endDate, ct));

    [HttpPost]
    [ClaimsAuthorize("FIN:TRN_CRIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RecurrenceRuleResponse>> Create([FromBody] CreateRecurrenceRuleRequest request, CancellationToken ct)
        => CustomResponse(await _recurrenceService.CreateAsync(request, UsuarioId, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RecurrenceRuleResponse>> Update(string id, [FromBody] UpdateRecurrenceRuleRequest request, CancellationToken ct)
        => CustomResponse(await _recurrenceService.UpdateAsync(id, request, UsuarioId, ct));

    [HttpPatch("{id}/amount")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RecurrenceRuleResponse>> UpdateAmount(string id, [FromBody] UpdateRecurrenceAmountRequest request, CancellationToken ct)
        => CustomResponse(await _recurrenceService.UpdateAmountAsync(id, request, UsuarioId, ct));

    [HttpPatch("{id}/pause")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<RecurrenceRuleResponse>> Pause(string id, CancellationToken ct)
        => CustomResponse(await _recurrenceService.PauseAsync(id, UsuarioId, ct));

    [HttpPatch("{id}/resume")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<RecurrenceRuleResponse>> Resume(string id, CancellationToken ct)
        => CustomResponse(await _recurrenceService.ResumeAsync(id, UsuarioId, ct));

    [HttpPatch("{id}/cancel")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<RecurrenceRuleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<RecurrenceRuleResponse>> Cancel(string id, [FromQuery] DateTime? endDate, CancellationToken ct)
        => CustomResponse(await _recurrenceService.CancelAsync(id, UsuarioId, endDate, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize("FIN:TRN_EXCLUIR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    public async Task<ActionResult<bool>> Delete(string id, CancellationToken ct)
        => CustomResponse(await _recurrenceService.DeleteAsync(id, UsuarioId, ct));
}
