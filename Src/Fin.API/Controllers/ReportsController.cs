using Fin.API.Extensions;
using Fin.Application.DTOs;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fin.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : MainController
{
    private readonly IPatrimonyReportService _patrimonyService;
    private readonly IAnalyticsReportService _analyticsService;
    private readonly IMonthlySnapshotService _snapshotService;

    public ReportsController(
        IPatrimonyReportService patrimonyService,
        IAnalyticsReportService analyticsService,
        IMonthlySnapshotService snapshotService,
        IUser appUser,
        INotificador notificador) : base(notificador, appUser)
    {
        _patrimonyService = patrimonyService;
        _analyticsService = analyticsService;
        _snapshotService = snapshotService;
    }

    [HttpGet("net-worth")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<NetWorthResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<NetWorthResponse>> GetNetWorth([FromQuery] int months = 12, CancellationToken ct = default)
        => CustomResponse(await _patrimonyService.GetNetWorthAsync(UsuarioId, months, ct));

    [HttpPost("snapshots/recalculate")]
    [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<MonthlySnapshotDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MonthlySnapshotDto>> RecalculateSnapshot([FromQuery] string? competence = null, CancellationToken ct = default)
        => CustomResponse(await _snapshotService.RecalculateMonthAsync(UsuarioId, competence, ct));

    [HttpGet("cash-flow-forecast")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CashFlowForecastResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CashFlowForecastResponse>> GetCashFlowForecast(
        [FromQuery] int months = 6,
        [FromQuery] string? walletId = null,
        CancellationToken ct = default)
        => CustomResponse(await _patrimonyService.GetCashFlowForecastAsync(UsuarioId, months, walletId, ct));

    [HttpGet("financial-health")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<FinancialHealthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinancialHealthResponse>> GetFinancialHealth(
        [FromQuery] string? competence = null,
        CancellationToken ct = default)
        => CustomResponse(await _analyticsService.GetFinancialHealthAsync(UsuarioId, competence, ct));

    [HttpGet("calendar")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<CalendarReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CalendarReportResponse>> GetCalendar(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] string? walletId = null,
        [FromQuery] string? creditCardId = null,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return CustomResponse(await _analyticsService.GetCalendarAsync(
            UsuarioId,
            year ?? now.Year,
            month ?? now.Month,
            walletId,
            creditCardId,
            ct));
    }

    [HttpGet("comparative")]
    [ClaimsAuthorize(FinPermissions.Transactions.Read)]
    [ProducesResponseType(typeof(ResponseSuccessDTO<ComparativeReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ComparativeReportResponse>> GetComparative(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] AccountingRegime regime = AccountingRegime.Accrual,
        [FromQuery] string? walletId = null,
        [FromQuery] string? creditCardId = null,
        [FromQuery] string? categoryId = null,
        CancellationToken ct = default)
    {
        var filter = new ComparativeReportFilter
        {
            StartDate = startDate,
            EndDate = endDate,
            Regime = regime,
            WalletId = walletId,
            CreditCardId = creditCardId,
            CategoryId = categoryId
        };
        return CustomResponse(await _analyticsService.GetComparativeAsync(UsuarioId, filter, ct));
    }
}
