using Fin.Application.DTOs;
using Fin.Domain.Models;
using Fin.Application.Notificacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces.Services;
using Fin.API.Extensions;

namespace Fin.Api.Controllers
{
    [ApiController]
    [Route("api/transacoes")]
    [Authorize]
    public class TransacoesController : MainController
    {
        private readonly ITransacaoService _transacaoService;

        public TransacoesController(
            ITransacaoService service,
            IUser appUser,
            INotificador notificador) : base(notificador, appUser)
        {
            _transacaoService = service;
        }

        /// <summary>
        /// Obtém o saldo atual total do usuário.
        /// </summary>
        /// <returns>O valor do saldo total.</returns>
        /// <response code="200">Retorna o saldo atual.</response>
        [HttpGet("saldo")]
        [DeprecatedEndpoint("/api/transactions/balance")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<decimal>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<decimal>> GetSaldoAtual() =>
            CustomResponse(await _transacaoService.GetSaldoTotalAsync(UsuarioId));

        [HttpGet("saldo-resumo")]
        [DeprecatedEndpoint("/api/transactions/balance-summary")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<BalanceSummaryResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<BalanceSummaryResponse>> GetSaldoResumo([FromQuery] string? walletId = null) =>
            CustomResponse(await _transacaoService.GetBalanceSummaryAsync(UsuarioId, walletId));

        /// <summary>
        /// Lista as transações do usuário autenticado de forma paginada.
        /// </summary>
        /// <param name="page">Número da página (padrão: 1).</param>
        /// <param name="pageSize">Quantidade de itens por página (padrão: 50, máximo: 200).</param>
        /// <returns>Resultado paginado de transações.</returns>
        /// <response code="200">Retorna a página de transações solicitada.</response>
        [HttpGet]
        [DeprecatedEndpoint("/api/transactions")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<PagedResultDTO<TransacaoDTO>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResultDTO<TransacaoDTO>>> GetTransacoes(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? walletId = null) =>
            CustomResponse(await _transacaoService.ListTransactionsAsync(UsuarioId, page, pageSize, walletId));

        /// <summary>
        /// Filtra as transações por um período específico.
        /// </summary>
        /// <param name="startDate">Data de início do período.</param>
        /// <param name="endDate">Data de fim do período.</param>
        /// <returns>Uma lista de transações filtradas.</returns>
        /// <response code="200">Retorna a lista de transações filtradas.</response>
        [HttpGet("periodo")]
        [DeprecatedEndpoint("/api/transactions/period")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<IEnumerable<TransacaoDTO>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<TransacaoDTO>>> FiltrarTransacoes(
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] string? walletId = null)
            => CustomResponse(await _transacaoService.ListTransactionsByPeriodAsync(
                UsuarioId,
                startDate,
                endDate,
                walletId
            ));

        /// <summary>
        /// Obtém os valores de receita e despesa agrupados por mês de um certo período
        /// </summary>
        /// <param name="startDate">Data de início do período.</param>
        /// <param name="endDate">Data de fim do período.</param>
        /// <returns>Uma lista de receita e despesas agrupadas por mês.</returns>
        /// <response code="200">Retorna a lista de receitas e despesas agrupadas.</response>
        [HttpGet("saldo-mes")]
        [DeprecatedEndpoint("/api/transactions/monthly-summary")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<IEnumerable<SaldoMensalDTO>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<SaldoMensalDTO>>> ObterReceitaDespesaPorMes(
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate)
            => CustomResponse(await _transacaoService.GetValuesByMonth(
                UsuarioId,
                startDate,
                endDate
            ));

        /// <summary>
        /// Cria uma nova transação financeira.
        /// </summary>
        /// <param name="transacao">Os dados da transação a ser criada.</param>
        /// <returns>A transação criada.</returns>
        /// <response code="200">Transação criada com sucesso.</response>
        /// <response code="400">Se houver erros nos dados enviados.</response>
        [HttpPost("novo")]
        [DeprecatedEndpoint("/api/transactions")]
        [ClaimsAuthorize(FinPermissions.Transactions.Create)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<TransacaoDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<TransacaoDTO>> Post(
            [FromBody] TransactionRequest transacao,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
            => CustomResponse(await _transacaoService.CreateTransactionAsync(transacao, UsuarioId, idempotencyKey));

        [HttpPatch("{id}/settle")]
        [DeprecatedEndpoint("/api/transactions/{id}/settle")]
        [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<TransacaoDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<TransacaoDTO>> Settle(string id)
            => CustomResponse(await _transacaoService.SettleTransactionAsync(id, UsuarioId));

        [HttpPost("refund")]
        [DeprecatedEndpoint("/api/transactions/refund")]
        [ClaimsAuthorize(FinPermissions.Transactions.Create)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<TransacaoDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<TransacaoDTO>> CreateRefund(
            [FromBody] CreateRefundRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
            => CustomResponse(await _transacaoService.CreateRefundAsync(request, UsuarioId, idempotencyKey));

        /// <summary>
        /// Exclui uma transação específica.
        /// </summary>
        /// <param name="id">O ID da transação a ser excluída.</param>
        /// <returns>Status de sucesso.</returns>
        /// <response code="200">Transação excluída com sucesso.</response>
        /// <response code="404">Se a transação não for encontrada.</response>
        [HttpDelete("{id}")]
        [DeprecatedEndpoint("/api/transactions/{id}")]
        [ClaimsAuthorize(FinPermissions.Transactions.Delete)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<bool>),StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<bool>> Delete(string id) =>
            CustomResponse(await _transacaoService.DeleteTransactionAsync(id, UsuarioId));

        /// <summary>
        /// Obtém os detalhes de uma transação específica pelo ID.
        /// </summary>
        /// <param name="id">O ID da transação.</param>
        /// <returns>Os detalhes da transação.</returns>
        /// <response code="200">Retorna a transação solicitada.</response>
        /// <response code="404">Se a transação não for encontrada.</response>
        [HttpGet("{id}")]
        [DeprecatedEndpoint("/api/transactions/{id}")]
        [ClaimsAuthorize(FinPermissions.Transactions.Read)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<TransacaoDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<TransacaoDTO>> GetById(string id) =>
            CustomResponse(await _transacaoService.GetTransactionAsync(id, UsuarioId));

        /// <summary>
        /// Atualiza os dados de uma transação existente.
        /// </summary>
        /// <param name="id">O ID da transação a ser atualizada.</param>
        /// <param name="transacao">Novos dados da transação.</param>
        /// <returns>A transação atualizada.</returns>
        /// <response code="200">Transação atualizada com sucesso.</response>
        /// <response code="400">Se houver erros nos dados enviados.</response>
        [HttpPut("{id}")]
        [DeprecatedEndpoint("/api/transactions/{id}")]
        [ClaimsAuthorize(FinPermissions.Transactions.Edit)]
        [ProducesResponseType(typeof(ResponseSuccessDTO<TransacaoDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ResponseErrorDTO), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<TransacaoDTO>> Update(string id, [FromBody] TransacaoDTO transacao)
            => CustomResponse(await _transacaoService.UpdateTransactionAsync(id, transacao, UsuarioId));

        /// <summary>
        /// Endpoint de verificação de disponibilidade (Health Check).
        /// </summary>
        /// <returns>Status 200 OK.</returns>
        [HttpGet("health")]
        [DeprecatedEndpoint("/health")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public ActionResult WakeUp()
            => Ok();
    }
}
