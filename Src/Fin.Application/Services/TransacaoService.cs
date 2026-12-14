using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Validations;

namespace Fin.Application.Services
{
    public class TransactionService : BaseService, ITransacaoService
    {
        private readonly ITransacaoRepository _repository;
        private readonly ICategoriaRepository _categoriaRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public TransactionService(
            ITransacaoRepository repository,
            ICategoriaRepository categoriaRepository,
            IUnitOfWork unitOfWork,
            INotificador notificador,
            IMapper mapper)
            : base(notificador)
        {
            _repository = repository;
            _categoriaRepository = categoriaRepository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        #region Consultas

        public async Task<decimal> GetSaldoTotalAsync(string userId)
        {
            var now = DateTime.UtcNow;

            var inicioProximoMes = new DateTime(
                now.Year,
                now.Month,
                1,
                0, 0, 0,
                DateTimeKind.Utc
            ).AddMonths(1);

            return await ExecuteAsync(
                async () => await _repository.GetSaldoTotal(userId, inicioProximoMes));
        }

        public async Task<IEnumerable<TransacaoDTO>> ListTransactionsAsync(string userId)
            => _mapper.Map<IEnumerable<TransacaoDTO>>(
                await ExecuteAsync(
                    async () => await _repository.GetAllAsync(userId)));

        public async Task<TransacaoDTO> GetTransactionAsync(string id, string userId)
        {
            var transacao = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(id, userId)
                );

            if (transacao == null)
                return RetornaErroProcessamento<TransacaoDTO>("Transação não existe!");

            if (transacao.UserId != userId)
                return RetornaErroProcessamento<TransacaoDTO>("Você não tem permissão para ver essa Transação!");

            return _mapper.Map<TransacaoDTO>(transacao);
        }

        public async Task<IEnumerable<TransacaoDTO>> ListTransactionsByPeriodAsync(string userId, DateTime? startDate, DateTime? endDate)
        {
            if (startDate is null || endDate is null)
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("As datas iniciais e finais são obrigatórias!");

            var start = startDate.Value;
            var end = endDate.Value;

            if (start > end)
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("A data de fim deve ser maior que a data de início!");

            var (inicioUtc, fimUtc) = ObterLimitesPeriodoUtc(start, end);
            var transacoes = await ExecuteAsync(
                async () => await _repository.GetByPeriodAsync(userId, inicioUtc, fimUtc)
                );

            var result = _mapper.Map<IEnumerable<TransacaoDTO>>(transacoes);
            if (result is null)
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("Houve um problema ao buscar as transações!");

            return result;
        }

        public async Task<IEnumerable<SaldoMensalDTO>> GetValuesByMonth(string userId, DateTime? startDate, DateTime? endDate)
        {
            if (startDate is null || endDate is null)
                return RetornaErroProcessamento<IEnumerable<SaldoMensalDTO>>("As datas iniciais e finais são obrigatórias!");

            var start = startDate.Value;
            var end = endDate.Value;

            if (start > end)
                return RetornaErroProcessamento<IEnumerable<SaldoMensalDTO>>("A data de fim deve ser maior que a data de início!");

            var (inicioUtc, fimUtc) = ObterLimitesPeriodoUtc(start, end);

            return await ExecuteAsync(
                async () => await _repository.GetValuesByMonth(userId, inicioUtc, fimUtc)
                );
        }

        #endregion

        #region Criação

        public async Task<TransacaoDTO> CreateTransactionAsync(TransactionRequest transactionRequest, string userId)
        {
            var agora = DateTime.UtcNow;
            var transacao = transactionRequest.ToDomain();
            transacao.UserId = userId;
            transacao.DataMovimentacao = NormalizarDataUtc(transacao.DataMovimentacao);
            transacao.CreatedAt = agora;
            transacao.UpdatedAt = agora;
            transacao.Titulo = transacao.Titulo?.Trim();

            var parcelado = transacao.Type == TransacaoType.Despesa && transacao.IsRecurring;
            var recorrente = transacao.Type == TransacaoType.Renda && transacao.IsRecurring;

            if (!parcelado) transacao.Parcelas = null;
            transacao.ParcelaAtual = null;

            var categoria = await ValidarAsync(transacao, userId, categoriaAtualId: null);
            if (categoria is null)
                return null;

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                List<Transacao> filhas = new();

                if (recorrente)
                {
                    ConfigurarRecorrenciaRenda(transacao);
                    filhas = GerarListaDeRecorrencia(transacao);
                }
                else if (parcelado)
                {
                    filhas = AplicarParcelamento(transacao, transacao.Titulo, transacao.Valor, transacao.Parcelas!.Value);
                }

                if (!await ExecuteAsync(async () => await _repository.AddAsync(transacao)))
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao salvar transação!");

                if (filhas.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.AddRangeAsync(filhas)))
                    return RetornaErroProcessamento<TransacaoDTO>("Houve um erro ao salvar as parcelas/recorrências!");

                transacao.Categoria = categoria;
                return _mapper.Map<TransacaoDTO>(transacao);
            }));
        }

        #endregion

        #region Atualização

        public async Task<TransacaoDTO> UpdateTransactionAsync(string id, TransacaoDTO transacaoDTO, string userId)
        {
            var existente = await ExecuteAsync(async () => await _repository.GetByIdAsync(id, userId));
            if (existente == null)
                return RetornaErroProcessamento<TransacaoDTO>("Transação não encontrada!");

            if (existente.UserId != userId)
                return RetornaErroProcessamento<TransacaoDTO>("Você não tem permissão para atualizar essa transação!");

            transacaoDTO.Id = existente.Id;
            transacaoDTO.UserId = existente.UserId;
            transacaoDTO.Type = existente.Type;

            return existente.ParentTransactionId is not null
                ? await AtualizarFilhaAsync(existente, transacaoDTO, userId)
                : await AtualizarPrincipalAsync(existente, transacaoDTO, userId);
        }

        private async Task<TransacaoDTO> AtualizarFilhaAsync(Transacao existente, TransacaoDTO dto, string userId)
        {
            if (existente.Type == TransacaoType.Despesa)
            {
                if (dto.IsRecurring || (dto.Parcelas.HasValue && dto.Parcelas != existente.Parcelas))
                    return RetornaErroProcessamento<TransacaoDTO>(
                        "Não é permitido alterar o parcelamento a partir de uma parcela filha. Edite a primeira parcela.");
            }
            else if (!dto.IsRecurring)
            {
                return RetornaErroProcessamento<TransacaoDTO>(
                    "Não é permitido alterar a recorrência a partir de um lançamento filho. Edite a transação principal.");
            }

            var candidato = new Transacao
            {
                UserId = userId,
                Type = existente.Type,
                Titulo = dto.Titulo?.Trim(),
                Valor = dto.Valor,
                CategoriaId = dto.CategoriaId,
                DataMovimentacao = NormalizarDataUtc(dto.DataMovimentacao),
                IsRecurring = existente.IsRecurring,
                Parcelas = existente.Parcelas
            };

            var categoria = await ValidarAsync(candidato, userId, existente.CategoriaId);
            if (categoria is null)
                return null;

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                existente.Titulo = candidato.Titulo;
                existente.Valor = candidato.Valor;
                existente.CategoriaId = candidato.CategoriaId;
                existente.DataMovimentacao = candidato.DataMovimentacao;
                existente.UpdatedAt = DateTime.UtcNow;

                if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existente)))
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao atualizar transação!");

                existente.Categoria = categoria;
                return _mapper.Map<TransacaoDTO>(existente);
            }));
        }

        private async Task<TransacaoDTO> AtualizarPrincipalAsync(Transacao existente, TransacaoDTO dto, string userId)
        {
            var eraParcelada = existente.IsRecurring && existente.Type == TransacaoType.Despesa;
            var ficaParcelada = dto.IsRecurring && existente.Type == TransacaoType.Despesa;
            var ficaRecorrente = dto.IsRecurring && existente.Type == TransacaoType.Renda;

            List<Transacao> filhasAtuais = new();
            if (existente.IsRecurring)
            {
                filhasAtuais = await ExecuteAsync(async () => await _repository.GetByParentTransactionId(existente.Id))
                               ?? new List<Transacao>();
            }

            // Se o valor não mudou, o frontend reenviou o valor da 1ª parcela: reconstrói o total exato.
            var valorAlvo = eraParcelada && dto.Valor == existente.Valor
                ? existente.Valor + filhasAtuais.Sum(f => f.Valor)
                : dto.Valor;

            var candidato = new Transacao
            {
                UserId = userId,
                Type = existente.Type,
                Titulo = dto.Titulo?.Trim(),
                Valor = valorAlvo,
                CategoriaId = dto.CategoriaId,
                DataMovimentacao = NormalizarDataUtc(dto.DataMovimentacao),
                IsRecurring = dto.IsRecurring,
                Parcelas = ficaParcelada ? dto.Parcelas : null
            };

            var categoria = await ValidarAsync(candidato, userId, existente.CategoriaId);
            if (categoria is null)
                return null;

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var tituloBase = (eraParcelada || ficaParcelada)
                    ? Transacao.ExtrairTituloBaseParcela(candidato.Titulo)
                    : candidato.Titulo;

                existente.Titulo = tituloBase;
                existente.Valor = valorAlvo;
                existente.CategoriaId = candidato.CategoriaId;
                existente.DataMovimentacao = candidato.DataMovimentacao;
                existente.IsRecurring = dto.IsRecurring;
                existente.UpdatedAt = DateTime.UtcNow;
                existente.Parcelas = null;
                existente.ParcelaAtual = null;
                existente.RecorrenciaType = null;
                existente.RecorrenciaEndDate = null;

                List<Transacao> novasFilhas = new();

                if (ficaRecorrente)
                {
                    ConfigurarRecorrenciaRenda(existente);
                    novasFilhas = GerarListaDeRecorrencia(existente);
                }
                else if (ficaParcelada)
                {
                    novasFilhas = AplicarParcelamento(existente, tituloBase, valorAlvo, candidato.Parcelas!.Value);
                }

                if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existente)))
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao atualizar transação!");

                if (filhasAtuais.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.RemoveRangeAsync(filhasAtuais)))
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao remover recorrências!");

                if (novasFilhas.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.AddRangeAsync(novasFilhas)))
                    return RetornaErroProcessamento<TransacaoDTO>("Houve um erro ao salvar as parcelas/recorrências!");

                existente.Categoria = categoria;
                return _mapper.Map<TransacaoDTO>(existente);
            }));
        }

        #endregion

        #region Exclusão

        public async Task<bool> DeleteTransactionAsync(string id, string usuarioId)
        {
            var existing = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(id, usuarioId));
            if (existing == null)
                return RetornaErroProcessamento<bool>("Transação não encontrada!");

            if (existing.UserId != usuarioId)
                return RetornaErroProcessamento<bool>("Você não tem permissão para excluir essa transação!");

            if (existing.ParentTransactionId is not null && existing.Type == TransacaoType.Despesa)
                return RetornaErroProcessamento<bool>(
                    "Não é permitido excluir uma parcela individualmente. Exclua ou edite o parcelamento pela primeira parcela.");

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (existing.ParentTransactionId is null)
                {
                    var filhas = await ExecuteAsync(
                        async () => await _repository.GetByParentTransactionId(existing.Id));

                    if (filhas is { Count: > 0 } &&
                        !await ExecuteAsync(async () => await _repository.RemoveRangeAsync(filhas)))
                        return RetornaErroProcessamento<bool>("Houve uma falha ao excluir as recorrências!");
                }

                if (!await ExecuteAsync(async () => await _repository.DeleteAsync(existing)))
                    return RetornaErroProcessamento<bool>("Houve um problema ao excluir a transação!");

                return true;
            }));
        }

        #endregion

        #region Helpers

        private static DateTime NormalizarDataUtc(DateTime data)
            => DateTime.SpecifyKind(data.Date, DateTimeKind.Utc);

        private static (DateTime InicioUtc, DateTime FimUtc) ObterLimitesPeriodoUtc(DateTime start, DateTime end)
            => (
                DateTime.SpecifyKind(start.Date, DateTimeKind.Utc),
                DateTime.SpecifyKind(end.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            );

        private async Task<Categoria?> ValidarAsync(Transacao candidato, string userId, string? categoriaAtualId)
        {
            var resultado = new TransacaoValidation().Validate(candidato);
            if (!resultado.IsValid)
            {
                RetornaSerieErrosProcessamento<Categoria>(
                    resultado.Errors.Select(e => e.ErrorMessage).Distinct());
                return null;
            }

            var categoria = await ExecuteAsync(
                async () => await _categoriaRepository.GetByIdAsync(candidato.CategoriaId, userId));

            if (categoria is null)
            {
                if (!_notificador.TemNotificacao())
                    RetornaErroProcessamento<Categoria>("Categoria não encontrada!");
                return null;
            }

            if (!categoria.IsDefault && categoria.UserId != userId)
            {
                RetornaErroProcessamento<Categoria>("Você não tem permissão para utilizar esta categoria.");
                return null;
            }

            if (categoria.Type != candidato.Type)
            {
                RetornaErroProcessamento<Categoria>("O tipo da categoria não é compatível com o tipo da transação.");
                return null;
            }

            if (categoriaAtualId != candidato.CategoriaId)
            {
                var oculta = await ExecuteAsync(
                    async () => await _categoriaRepository.IsCategoryHiddenAsync(userId, categoria.Id));

                if (oculta)
                {
                    RetornaErroProcessamento<Categoria>("A categoria selecionada está oculta. Escolha uma categoria ativa.");
                    return null;
                }
            }

            return categoria;
        }

        private static void ConfigurarRecorrenciaRenda(Transacao origem)
        {
            origem.RecorrenciaType = RecorrenciaType.Mensalmente;
            origem.RecorrenciaEndDate = origem.DataMovimentacao.AddMonths(Transacao.MesesJanelaRecorrencia - 1);
            origem.Parcelas = null;
            origem.ParcelaAtual = null;
        }

        /// <summary>
        /// Ajusta a transação principal como parcela 1/N (rateio exato) e devolve as parcelas 2..N.
        /// </summary>
        private static List<Transacao> AplicarParcelamento(Transacao origem, string tituloBase, decimal valorTotal, int parcelas)
        {
            var valores = Transacao.CalcularValoresParcelas(valorTotal, parcelas);
            var agora = DateTime.UtcNow;

            origem.IsRecurring = true;
            origem.Parcelas = parcelas;
            origem.ParcelaAtual = 1;
            origem.Valor = valores[0];
            origem.Titulo = Transacao.FormatarTituloParcela(tituloBase, 1, parcelas);

            var filhas = new List<Transacao>(parcelas - 1);
            for (var i = 2; i <= parcelas; i++)
            {
                filhas.Add(new Transacao
                {
                    UserId = origem.UserId,
                    Valor = valores[i - 1],
                    Type = TransacaoType.Despesa,
                    Titulo = Transacao.FormatarTituloParcela(tituloBase, i, parcelas),
                    CategoriaId = origem.CategoriaId,
                    IsRecurring = false,
                    ParcelaAtual = i,
                    Parcelas = parcelas,
                    ParentTransactionId = origem.Id,
                    DataMovimentacao = origem.DataMovimentacao.AddMonths(i - 1),
                    CreatedAt = agora,
                    UpdatedAt = agora
                });
            }

            return filhas;
        }

        private static List<Transacao> GerarListaDeRecorrencia(Transacao origem)
        {
            var agora = DateTime.UtcNow;
            var transacoes = new List<Transacao>(Transacao.MesesJanelaRecorrencia - 1);

            for (var i = 1; i < Transacao.MesesJanelaRecorrencia; i++)
            {
                transacoes.Add(new Transacao
                {
                    UserId = origem.UserId,
                    Valor = origem.Valor,
                    Type = origem.Type,
                    Titulo = origem.Titulo,
                    CategoriaId = origem.CategoriaId,
                    IsRecurring = true,
                    RecorrenciaType = origem.RecorrenciaType,
                    ParentTransactionId = origem.Id,
                    DataMovimentacao = origem.DataMovimentacao.AddMonths(i),
                    CreatedAt = agora,
                    UpdatedAt = agora
                });
            }

            return transacoes;
        }

        #endregion
    }
}
