using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/goals")]
[Authorize]
public class GoalsController : MainController
{
    private readonly IGoalService _goalService;

    public GoalsController(
        IGoalService goalService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _goalService = goalService;
    }

    [HttpGet]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalsSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancialGoalsSummaryResponse>> GetAll(
        [FromQuery] GoalStatus? status = null,
        [FromQuery] GoalLinkType? linkType = null,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.ListGoalsAsync(UsuarioId, status, linkType, ct));

    [HttpGet("resolve")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<FinancialGoalResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FinancialGoalResponse>>> Resolve(
        [FromQuery] string? q,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.ResolveAsync(UsuarioId, q ?? string.Empty, ct));

    [HttpGet("{id}")]
    [ClaimsAuthorize("FIN:TRN_LER")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> GetById(string id, CancellationToken ct = default)
        => CustomResponse(await _goalService.GetByIdAsync(UsuarioId, id, ct));

    [HttpPost]
    [ClaimsAuthorize("FIN:TRN_CRIAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> Create(
        [FromBody] CreateFinancialGoalRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.CreateAsync(UsuarioId, request, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> Update(
        string id,
        [FromBody] UpdateFinancialGoalRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.UpdateAsync(UsuarioId, id, request, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize("FIN:TRN_EXCLUIR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Delete(string id, CancellationToken ct = default)
        => CustomResponse(await _goalService.DeleteAsync(UsuarioId, id, ct));

    [HttpPost("{id}/contribute")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> Contribute(
        string id,
        [FromBody] GoalContributionRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.AddContributionAsync(UsuarioId, id, request, ct));

    [HttpPost("{id}/withdraw")]
    [ClaimsAuthorize("FIN:TRN_EDITAR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> Withdraw(
        string id,
        [FromBody] GoalContributionRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.WithdrawContributionAsync(UsuarioId, id, request, ct));

    [HttpDelete("{id}/contributions/{contributionId}")]
    [ClaimsAuthorize("FIN:TRN_EXCLUIR")]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialGoalResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialGoalResponse>> DeleteContribution(
        string id,
        string contributionId,
        CancellationToken ct = default)
        => CustomResponse(await _goalService.DeleteContributionAsync(UsuarioId, id, contributionId, ct));
}
