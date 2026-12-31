using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/installments")]
[Authorize]
public class InstallmentsController : MainController
{
    private readonly IInstallmentService _installmentService;

    public InstallmentsController(
        IInstallmentService installmentService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _installmentService = installmentService;
    }

    [HttpGet]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<IReadOnlyList<InstallmentPlanResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InstallmentPlanResponse>>> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] string? competence = null,
        CancellationToken ct = default)
        => CustomResponse(await _installmentService.ListAsync(UsuarioId, status, competence, ct));

    [HttpPost]
    [ClaimsAuthorize(FinPermissions.Transactions.Create)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<InstallmentPlanResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InstallmentPlanResponse>> Create([FromBody] CreateInstallmentPlanRequest request, CancellationToken ct)
        => CustomResponse(await _installmentService.CreateAsync(request, UsuarioId, ct));

    [HttpDelete("{id}")]
    [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<bool>> Delete(string id, CancellationToken ct)
        => CustomResponse(await _installmentService.DeleteAsync(id, UsuarioId, ct));
}
