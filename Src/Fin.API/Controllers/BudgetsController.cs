using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/budgets")]
[Authorize]
public class BudgetsController : MainController
{
    private readonly IBudgetService _budgetService;
    private readonly IAllocationRuleService _allocationRuleService;

    public BudgetsController(
        IBudgetService budgetService,
        IAllocationRuleService allocationRuleService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _budgetService = budgetService;
        _allocationRuleService = allocationRuleService;
    }

    [HttpGet]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<MonthlyBudgetsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MonthlyBudgetsResponse>> GetMonthlyBudgets(
        [FromQuery] string? competence = null,
        CancellationToken ct = default)
        => CustomResponse(await _budgetService.GetMonthlyBudgetsAsync(UsuarioId, competence, ct));

    [HttpPost]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CategoryBudgetItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryBudgetItemResponse>> Create(
        [FromBody] CreateCategoryBudgetRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _budgetService.CreateBudgetAsync(UsuarioId, request, ct));

    [HttpPut("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CategoryBudgetItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryBudgetItemResponse>> Update(
        string id,
        [FromBody] UpdateCategoryBudgetRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _budgetService.UpdateBudgetAsync(UsuarioId, id, request, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Delete(string id, CancellationToken ct = default)
        => CustomResponse(await _budgetService.DeleteBudgetAsync(UsuarioId, id, ct));

    [HttpPost("copy-previous")]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CopyPreviousBudgetsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CopyPreviousBudgetsResponse>> CopyPrevious(
        [FromBody] CopyPreviousBudgetsRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _budgetService.CopyFromPreviousMonthAsync(UsuarioId, request, ct));

    [HttpGet("allocation-rule")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<AllocationRuleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<AllocationRuleResponse>> GetAllocationRule(CancellationToken ct = default)
        => CustomResponse(await _allocationRuleService.GetAllocationRuleAsync(UsuarioId, ct));

    [HttpPut("allocation-rule")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<AllocationRuleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AllocationRuleResponse>> UpsertAllocationRule(
        [FromBody] UpsertAllocationRuleRequest request,
        CancellationToken ct = default)
        => CustomResponse(await _allocationRuleService.UpsertAllocationRuleAsync(UsuarioId, request, ct));

    [HttpGet("allocation-rule/summary")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<AllocationSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AllocationSummaryResponse>> GetAllocationSummary(
        [FromQuery] string? competence = null,
        CancellationToken ct = default)
        => CustomResponse(await _allocationRuleService.GetAllocationSummaryAsync(UsuarioId, competence, ct));
}
