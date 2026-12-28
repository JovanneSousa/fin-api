using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Validations;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services
{
    public class TransactionService : BaseService, ITransacaoService
    {
        private readonly ITransacaoRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly ICreditCardRepository? _creditCardRepository;
        private readonly IInvoiceRepository? _invoiceRepository;
        private readonly IInstallmentPlanRepository? _installmentPlanRepository;
        private readonly ICategoryValidator _categoryValidator;
        private readonly IWalletResolver? _walletResolver;
        private readonly IInvoiceAllocationService? _invoiceAllocation;

        public TransactionService(
            ITransacaoRepository repository,
            ICategoriaRepository categoriaRepository,
            IUnitOfWork unitOfWork,
            INotificador notificador,
            IMapper mapper,
            ILogger<TransactionService> logger = null,
            IWalletRepository? walletRepository = null,
            ICreditCardRepository? creditCardRepository = null,
            IInvoiceRepository? invoiceRepository = null,
            IInstallmentPlanRepository? installmentPlanRepository = null,
            ICategoryValidator? categoryValidator = null,
            IWalletResolver? walletResolver = null,
            IInvoiceAllocationService? invoiceAllocation = null)
            : base(notificador, logger)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _creditCardRepository = creditCardRepository;
            _invoiceRepository = invoiceRepository;
            _installmentPlanRepository = installmentPlanRepository;
            _categoryValidator = categoryValidator ?? new CategoryValidator(categoriaRepository, notificador);
            _walletResolver = walletResolver ?? (walletRepository is not null ? new WalletResolver(walletRepository, notificador) : null);
            _invoiceAllocation = invoiceAllocation ?? (creditCardRepository is not null && invoiceRepository is not null
                ? new InvoiceAllocationService(creditCardRepository, invoiceRepository, notificador)
                : null);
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

        public async Task<BalanceSummaryResponse> GetBalanceSummaryAsync(string userId, string? walletId = null)
        {
            var now = DateTime.UtcNow;
            var inicioProximoMes = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

            return await ExecuteAsync(
                async () => await _repository.GetBalanceSummaryAsync(userId, inicioProximoMes, walletId));
        }

        private const int DefaultPageSize = 50;
        private const int MaxPageSize = 200;

        public async Task<PagedResultDTO<TransacaoDTO>> ListTransactionsAsync(string userId, int page = 1, int pageSize = DefaultPageSize, string? walletId = null)
        {
            var normalizedPage = Math.Max(1, page);
            var normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

            var pagedResult = await ExecuteAsync(
                async () => await _repository.GetPagedAsync(userId, normalizedPage, normalizedPageSize, walletId));

            if (_notificador.TemNotificacao() || pagedResult.Items is null)
                return null;

            return new PagedResultDTO<TransacaoDTO>
            {
                Items = _mapper.Map<IEnumerable<TransacaoDTO>>(pagedResult.Items) ?? Enumerable.Empty<TransacaoDTO>(),
                Page = normalizedPage,
                PageSize = normalizedPageSize,
                TotalCount = pagedResult.TotalCount
            };
        }

        public async Task<TransacaoDTO> GetTransactionAsync(string id, string userId)
        {
            var transacao = await ExecuteAsync(
                async () => await _repository.GetByIdAsync(id, userId, asNoTracking: true)
                );

            if (transacao == null)
            {
                _logger.LogWarning("Transação {TransacaoId} não encontrada para o usuário {UserId}", id, userId);
                return RetornaErroProcessamento<TransacaoDTO>("Transação não existe!");
            }

            if (transacao.UserId != userId)
            {
                _logger.LogWarning("Acesso negado à transação {TransacaoId} para o usuário {UserId}", id, userId);
                return RetornaErroProcessamento<TransacaoDTO>("Você não tem permissão para ver essa Transação!");
            }

            return _mapper.Map<TransacaoDTO>(transacao);
        }

        public async Task<IEnumerable<TransacaoDTO>> ListTransactionsByPeriodAsync(string userId, DateTime? startDate, DateTime? endDate, string? walletId = null)
        {
            if (startDate is null || endDate is null)
            {
                _logger.LogWarning("Consulta de transações por período com datas nulas para o usuário {UserId}", userId);
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("As datas iniciais e finais são obrigatórias!");
            }

            var start = startDate.Value;
            var end = endDate.Value;

            if (start > end)
            {
                _logger.LogWarning("Consulta de transações com intervalo inválido [{StartDate}..{EndDate}] para o usuário {UserId}", start, end, userId);
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("A data de fim deve ser maior que a data de início!");
            }

            var (inicioUtc, fimUtc) = ObterLimitesPeriodoUtc(start, end);
            var transacoes = await ExecuteAsync(
                async () => await _repository.GetByPeriodAsync(userId, inicioUtc, fimUtc, walletId)
                );

            var result = _mapper.Map<IEnumerable<TransacaoDTO>>(transacoes);
            if (result is null)
                return RetornaErroProcessamento<IEnumerable<TransacaoDTO>>("Houve um problema ao buscar as transações!");

            return result;
        }

        public async Task<IEnumerable<SaldoMensalDTO>> GetValuesByMonth(string userId, DateTime? startDate, DateTime? endDate)
        {
            if (startDate is null || endDate is null)
            {
                _logger.LogWarning("Consulta de saldo mensal com datas nulas para o usuário {UserId}", userId);
                return RetornaErroProcessamento<IEnumerable<SaldoMensalDTO>>("As datas iniciais e finais são obrigatórias!");
            }

            var start = startDate.Value;
            var end = endDate.Value;

            if (start > end)
            {
                _logger.LogWarning("Consulta de saldo mensal com intervalo inválido [{StartDate}..{EndDate}] para o usuário {UserId}", start, end, userId);
                return RetornaErroProcessamento<IEnumerable<SaldoMensalDTO>>("A data de fim deve ser maior que a data de início!");
            }

            var (inicioUtc, fimUtc) = ObterLimitesPeriodoUtc(start, end);

            return await ExecuteAsync(
                async () => await _repository.GetValuesByMonth(userId, inicioUtc, fimUtc)
                );
        }

        #endregion

        #region Criação

        public async Task<TransacaoDTO> CreateTransactionAsync(TransactionRequest transactionRequest, string userId, string? idempotencyKey = null)
        {
            var cleanKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
            if (cleanKey is not null)
            {
                var existingByKey = await ExecuteAsync(async () => await _repository.GetByIdempotencyKeyAsync(userId, cleanKey));
                if (existingByKey is not null)
                    return _mapper.Map<TransacaoDTO>(existingByKey);
            }

            var agora = DateTime.UtcNow;
            var transacao = transactionRequest.ToDomain();
            transacao.UserId = userId;
            transacao.DataMovimentacao = NormalizarDataUtc(transacao.DataMovimentacao);
            transacao.Competence = Transacao.FormatCompetence(transacao.DataMovimentacao);
            transacao.IdempotencyKey = cleanKey;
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

            CreditCard? creditCard = null;
            if (!string.IsNullOrWhiteSpace(transactionRequest.CreditCardId))
            {
                if (transacao.Type != TransacaoType.Despesa)
                    return RetornaErroProcessamento<TransacaoDTO>("Cartão de crédito só pode ser utilizado em transações de despesa!");

                if (_invoiceAllocation is null)
                    return RetornaErroProcessamento<TransacaoDTO>("Módulo de cartões de crédito não configurado!");

                creditCard = await _invoiceAllocation.ValidateActiveCardAsync(transactionRequest.CreditCardId, userId);
                if (creditCard is null)
                    return null;

                transacao.WalletId = null;
            }
            else if (_walletResolver is not null)
            {
                transacao.WalletId = await _walletResolver.ResolveActiveWalletIdAsync(transacao.WalletId, userId);
                if (transacao.WalletId is null && _notificador.TemNotificacao())
                    return null;
            }

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                List<Transacao> filhas = new();

                InstallmentPlan? installmentPlan = null;
                if (recorrente)
                {
                    ConfigurarRecorrenciaRenda(transacao);
                    filhas = GerarListaDeRecorrencia(transacao);
                }
                else if (parcelado)
                {
                    var totalAmount = transacao.Valor;
                    var originalDescription = Transacao.ExtrairTituloBaseParcela(transacao.Titulo);
                    filhas = AplicarParcelamento(transacao, transacao.Titulo, totalAmount, transacao.Parcelas!.Value);

                    if (_installmentPlanRepository is not null)
                    {
                        installmentPlan = new InstallmentPlan
                        {
                            UserId = userId,
                            OriginalDescription = originalDescription,
                            TotalAmount = totalAmount,
                            TotalInstallments = transacao.Parcelas!.Value,
                            StartDate = transacao.DataMovimentacao,
                            CategoryId = transacao.CategoriaId,
                            WalletId = transacao.WalletId,
                            CreditCardId = creditCard?.Id,
                            Status = InstallmentPlanStatus.Active,
                            CreatedAt = agora,
                            UpdatedAt = agora
                        };
                        transacao.InstallmentPlanId = installmentPlan.Id;
                    }
                }

                foreach (var filha in filhas)
                {
                    filha.WalletId = transacao.WalletId;
                    filha.Nature = transacao.Nature;
                    filha.Origin = transacao.Origin;
                    filha.Competence = Transacao.FormatCompetence(filha.DataMovimentacao);
                    filha.Status = creditCard is not null ? TransactionStatus.Settled : TransactionStatus.Pending;
                    filha.InstallmentPlanId = installmentPlan?.Id;
                }

                if (installmentPlan is not null && _installmentPlanRepository is not null)
                {
                    if (!await ExecuteAsync(async () => await _installmentPlanRepository.AddAsync(installmentPlan)))
                        return RetornaErroProcessamento<TransacaoDTO>("Falha ao salvar plano de parcelamento!");
                }

                IReadOnlyList<string> affectedInvoiceIds = Array.Empty<string>();
                if (creditCard is not null && _invoiceAllocation is not null)
                {
                    var allToAllocate = new List<Transacao>(filhas.Count + 1) { transacao };
                    allToAllocate.AddRange(filhas);
                    affectedInvoiceIds = await _invoiceAllocation.AllocateSequentialAsync(creditCard, allToAllocate, transacao.DataMovimentacao);
                }

                if (!await ExecuteAsync(async () => await _repository.AddAsync(transacao)))
                {
                    _logger.LogError("Falha ao persistir nova transação para o usuário {UserId} [Tipo: {Tipo}, CategoriaId: {CategoriaId}]", userId, transacao.Type, transacao.CategoriaId);
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao salvar transação!");
                }

                if (filhas.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.AddRangeAsync(filhas)))
                {
                    _logger.LogError("Falha ao persistir {Quantidade} transações filhas da transação {ParentTransactionId}", filhas.Count, transacao.Id);
                    return RetornaErroProcessamento<TransacaoDTO>("Houve um erro ao salvar as parcelas/recorrências!");
                }

                if (affectedInvoiceIds.Count > 0 && _invoiceAllocation is not null)
                    await _invoiceAllocation.RecalculateInvoicesAsync(affectedInvoiceIds, userId);

                _logger.LogInformation(
                    "Transação criada {TransacaoId} para o usuário {UserId} [Tipo: {Tipo}, Recorrente: {IsRecurring}, Parcelas: {Parcelas}, FilhasGeradas: {Quantidade}, CategoriaId: {CategoriaId}]",
                    transacao.Id,
                    userId,
                    transacao.Type,
                    transacao.IsRecurring,
                    transacao.Parcelas,
                    filhas.Count,
                    transacao.CategoriaId);

                transacao.Categoria = categoria;
                return _mapper.Map<TransacaoDTO>(transacao);
            }));
        }

        public async Task<TransacaoDTO?> SettleTransactionAsync(string id, string userId)
        {
            var existente = await ExecuteAsync(async () => await _repository.GetByIdAsync(id, userId));
            if (existente is null)
                return RetornaErroProcessamento<TransacaoDTO>("Transação não encontrada!");

            if (existente.UserId != userId)
                return RetornaErroProcessamento<TransacaoDTO>("Você não tem permissão para efetivar essa transação!");

            if (existente.Status == TransactionStatus.Cancelled)
                return RetornaErroProcessamento<TransacaoDTO>("Não é possível efetivar uma transação cancelada!");

            if (existente.Status == TransactionStatus.Settled)
                return _mapper.Map<TransacaoDTO>(existente);

            existente.Settle();
            if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existente)))
                return RetornaErroProcessamento<TransacaoDTO>("Falha ao efetivar transação!");

            if (!string.IsNullOrWhiteSpace(existente.InstallmentPlanId) && _installmentPlanRepository is not null)
            {
                var plan = await ExecuteAsync(async () =>
                    await _installmentPlanRepository.GetByIdAsync(existente.InstallmentPlanId, userId, includeTransactions: true));
                if (plan is not null && plan.Status == InstallmentPlanStatus.Active)
                {
                    var settledCount = plan.Transactions.Count(t => t.Status == TransactionStatus.Settled);
                    if (settledCount >= plan.TotalInstallments)
                    {
                        plan.Status = InstallmentPlanStatus.Completed;
                        plan.UpdatedAt = DateTime.UtcNow;
                        await ExecuteAsync(async () => await _installmentPlanRepository.UpdateAsync(plan));
                    }
                }
            }

            return _mapper.Map<TransacaoDTO>(existente);
        }

        public async Task<TransacaoDTO?> CreateRefundAsync(CreateRefundRequest request, string userId, string? idempotencyKey = null)
        {
            var cleanKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
            if (cleanKey is not null)
            {
                var existingByKey = await ExecuteAsync(async () => await _repository.GetByIdempotencyKeyAsync(userId, cleanKey));
                if (existingByKey is not null)
                    return _mapper.Map<TransacaoDTO>(existingByKey);
            }

            if (string.IsNullOrWhiteSpace(request.RelatedTransactionId))
                return RetornaErroProcessamento<TransacaoDTO>("A transação original é obrigatória para registrar um estorno!");

            if (request.Amount <= 0)
                return RetornaErroProcessamento<TransacaoDTO>("O valor do estorno deve ser maior que zero!");

            var original = await ExecuteAsync(async () => await _repository.GetByIdAsync(request.RelatedTransactionId, userId, asNoTracking: true));
            if (original is null || original.UserId != userId)
                return RetornaErroProcessamento<TransacaoDTO>("Transação original não encontrada!");

            if (original.Type != TransacaoType.Despesa || original.Nature != TransactionNature.Expense)
                return RetornaErroProcessamento<TransacaoDTO>("Estornos só podem ser vinculados a transações de despesa!");

            if (original.Status == TransactionStatus.Cancelled)
                return RetornaErroProcessamento<TransacaoDTO>("Não é possível estornar uma transação cancelada!");

            var alreadyRefunded = await ExecuteAsync(async () => await _repository.GetRefundedAmountAsync(original.Id));
            if (alreadyRefunded + request.Amount > original.Valor)
                return RetornaErroProcessamento<TransacaoDTO>(
                    $"O valor do estorno excede o saldo estornável da despesa original (disponível: {original.Valor - alreadyRefunded:F2})!");

            var refundDateUtc = NormalizarDataUtc(request.RefundDate);
            var now = DateTime.UtcNow;

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                Invoice? targetInvoice = null;
                if (!string.IsNullOrWhiteSpace(original.InvoiceId))
                {
                    if (_invoiceAllocation is null)
                        return RetornaErroProcessamento<TransacaoDTO>("Módulo de cartões de crédito não configurado para estorno!");

                    targetInvoice = await _invoiceAllocation.ResolveRefundTargetInvoiceAsync(original.InvoiceId, userId, refundDateUtc);
                    if (targetInvoice is null)
                        return null;
                }

                var refund = new Transacao
                {
                    UserId = userId,
                    Type = TransacaoType.Despesa,
                    Nature = TransactionNature.Refund,
                    Status = TransactionStatus.Settled,
                    Origin = request.Origin,
                    IdempotencyKey = cleanKey,
                    Titulo = string.IsNullOrWhiteSpace(request.Description)
                        ? $"Estorno: {original.Titulo}"
                        : request.Description.Trim(),
                    Valor = request.Amount,
                    CategoriaId = original.CategoriaId,
                    WalletId = targetInvoice is null ? original.WalletId : null,
                    InvoiceId = targetInvoice?.Id,
                    RelatedTransactionId = original.Id,
                    DataMovimentacao = refundDateUtc,
                    Competence = targetInvoice?.Competence ?? Transacao.FormatCompetence(refundDateUtc),
                    IsRecurring = false,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                if (!await ExecuteAsync(async () => await _repository.AddAsync(refund)))
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao registrar estorno!");

                if (targetInvoice is not null && _invoiceRepository is not null)
                {
                    var invItems = await ExecuteAsync(async () => await _invoiceRepository.GetTransactionsByInvoiceIdAsync(targetInvoice.Id));
                    targetInvoice.RecalculateTotal(invItems);
                    await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(targetInvoice));
                }

                var dto = _mapper.Map<TransacaoDTO>(refund);
                if (original.Categoria is not null)
                    dto.Categoria = _mapper.Map<CategoriaDTO>(original.Categoria);
                return dto;
            }));
        }

        #endregion

        #region Atualização

        public async Task<TransacaoDTO> UpdateTransactionAsync(string id, TransacaoDTO transacaoDTO, string userId)
        {
            var existente = await ExecuteAsync(async () => await _repository.GetByIdAsync(id, userId));
            if (existente == null)
            {
                _logger.LogWarning("Tentativa de atualizar transação inexistente {TransacaoId} pelo usuário {UserId}", id, userId);
                return RetornaErroProcessamento<TransacaoDTO>("Transação não encontrada!");
            }

            if (existente.UserId != userId)
            {
                _logger.LogWarning("Tentativa não autorizada de atualizar transação {TransacaoId} pelo usuário {UserId}", id, userId);
                return RetornaErroProcessamento<TransacaoDTO>("Você não tem permissão para atualizar essa transação!");
            }

            if (existente.Nature == TransactionNature.InvoiceSettlement)
                return RetornaErroProcessamento<TransacaoDTO>("Pagamentos de fatura não podem ser editados diretamente.");

            if (existente.Nature == TransactionNature.Transfer)
                return RetornaErroProcessamento<TransacaoDTO>("Transferências entre carteiras não podem ser editadas diretamente.");

            if (existente.Nature == TransactionNature.BalanceAdjustment)
                return RetornaErroProcessamento<TransacaoDTO>("Ajustes de saldo não podem ser editados diretamente.");

            transacaoDTO.Id = existente.Id;
            transacaoDTO.UserId = existente.UserId;
            transacaoDTO.Type = existente.Type;

            return existente.ParentTransactionId is not null
                ? await AtualizarFilhaAsync(existente, transacaoDTO, userId)
                : await AtualizarPrincipalAsync(existente, transacaoDTO, userId);
        }

        private Task<bool> ValidarFaturasAbertasParaMutacaoAsync(IEnumerable<string?> invoiceIds, string userId)
            => _invoiceAllocation is null
                ? Task.FromResult(true)
                : _invoiceAllocation.EnsureInvoicesOpenAsync(invoiceIds, userId);

        private Task RecalcularFaturasAsync(IEnumerable<string?> invoiceIds, string userId)
            => _invoiceAllocation is null
                ? Task.CompletedTask
                : _invoiceAllocation.RecalculateInvoicesAsync(invoiceIds, userId);

        private async Task<TransacaoDTO> AtualizarFilhaAsync(Transacao existente, TransacaoDTO dto, string userId)
        {
            if (!await ValidarFaturasAbertasParaMutacaoAsync(new[] { existente.InvoiceId }, userId))
                return null;

            if (existente.Type == TransacaoType.Despesa)
            {
                if (dto.IsRecurring || (dto.Parcelas.HasValue && dto.Parcelas != existente.Parcelas))
                {
                    _logger.LogWarning("Tentativa inválida de alterar parcelamento a partir da parcela filha {TransacaoId} pelo usuário {UserId}", existente.Id, userId);
                    return RetornaErroProcessamento<TransacaoDTO>(
                        "Não é permitido alterar o parcelamento a partir de uma parcela filha. Edite a primeira parcela.");
                }
            }
            else if (!dto.IsRecurring)
            {
                _logger.LogWarning("Tentativa inválida de alterar recorrência a partir do lançamento filho {TransacaoId} pelo usuário {UserId}", existente.Id, userId);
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
                if (string.IsNullOrWhiteSpace(existente.InvoiceId))
                {
                    existente.Competence = Transacao.FormatCompetence(candidato.DataMovimentacao);
                    if (dto.Status == TransactionStatus.Pending || dto.Status == TransactionStatus.Settled)
                        existente.Status = dto.Status;
                }
                existente.UpdatedAt = DateTime.UtcNow;

                if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existente)))
                {
                    _logger.LogError("Falha ao atualizar transação filha {TransacaoId} para o usuário {UserId}", existente.Id, userId);
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao atualizar transação!");
                }

                await RecalcularFaturasAsync(new[] { existente.InvoiceId }, userId);

                _logger.LogInformation("Transação filha atualizada {TransacaoId} [ParentTransactionId: {ParentTransactionId}, UserId: {UserId}, Tipo: {Tipo}]", existente.Id, existente.ParentTransactionId, userId, existente.Type);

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

            var existingInvoiceIds = filhasAtuais
                .Select(f => f.InvoiceId)
                .Append(existente.InvoiceId)
                .ToList();

            if (!await ValidarFaturasAbertasParaMutacaoAsync(existingInvoiceIds, userId))
                return null;

            CreditCard? creditCard = null;
            if (!string.IsNullOrWhiteSpace(existente.InvoiceId) && _creditCardRepository is not null)
            {
                var cardId = existente.Invoice?.CreditCardId;
                if (string.IsNullOrWhiteSpace(cardId) && _invoiceRepository is not null)
                {
                    var inv = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(existente.InvoiceId, userId, includeDetails: false));
                    cardId = inv?.CreditCardId;
                }

                if (!string.IsNullOrWhiteSpace(cardId))
                    creditCard = await ExecuteAsync(async () => await _creditCardRepository.GetByIdAsync(cardId, userId, asNoTracking: true));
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

                if (creditCard is null)
                {
                    existente.Competence = Transacao.FormatCompetence(candidato.DataMovimentacao);
                    if (dto.Status == TransactionStatus.Pending || dto.Status == TransactionStatus.Settled)
                        existente.Status = dto.Status;
                }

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

                foreach (var filha in novasFilhas)
                {
                    filha.WalletId = existente.WalletId;
                    filha.Nature = existente.Nature;
                    filha.Origin = existente.Origin;
                    filha.Competence = Transacao.FormatCompetence(filha.DataMovimentacao);
                    filha.Status = creditCard is not null ? TransactionStatus.Settled : TransactionStatus.Pending;
                    filha.InstallmentPlanId = existente.InstallmentPlanId;
                }

                var affectedInvoiceIds = new HashSet<string?>(existingInvoiceIds);
                if (creditCard is not null && _invoiceAllocation is not null)
                {
                    var allToAllocate = new List<Transacao>(novasFilhas.Count + 1) { existente };
                    allToAllocate.AddRange(novasFilhas);
                    foreach (var invId in await _invoiceAllocation.AllocateSequentialAsync(creditCard, allToAllocate, existente.DataMovimentacao))
                        affectedInvoiceIds.Add(invId);
                }

                if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existente)))
                {
                    _logger.LogError("Falha ao atualizar transação {TransacaoId} para o usuário {UserId}", existente.Id, userId);
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao atualizar transação!");
                }

                if (filhasAtuais.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.RemoveRangeAsync(filhasAtuais)))
                {
                    _logger.LogError("Falha ao remover {Quantidade} transações filhas anteriores da transação {ParentTransactionId}", filhasAtuais.Count, existente.Id);
                    return RetornaErroProcessamento<TransacaoDTO>("Falha ao remover recorrências!");
                }

                if (novasFilhas.Count > 0 &&
                    !await ExecuteAsync(async () => await _repository.AddRangeAsync(novasFilhas)))
                {
                    _logger.LogError("Falha ao persistir {Quantidade} novas transações filhas da transação {ParentTransactionId}", novasFilhas.Count, existente.Id);
                    return RetornaErroProcessamento<TransacaoDTO>("Houve um erro ao salvar as parcelas/recorrências!");
                }

                await RecalcularFaturasAsync(affectedInvoiceIds, userId);

                _logger.LogInformation(
                    "Transação atualizada {TransacaoId} para o usuário {UserId} [Tipo: {Tipo}, Recorrente: {IsRecurring}, Parcelas: {Parcelas}, FilhasRemovidas: {FilhasRemovidas}, FilhasGeradas: {FilhasGeradas}]",
                    existente.Id,
                    userId,
                    existente.Type,
                    existente.IsRecurring,
                    existente.Parcelas,
                    filhasAtuais.Count,
                    novasFilhas.Count);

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
            {
                _logger.LogWarning("Tentativa de excluir transação inexistente {TransacaoId} pelo usuário {UserId}", id, usuarioId);
                return RetornaErroProcessamento<bool>("Transação não encontrada!");
            }

            if (existing.UserId != usuarioId)
            {
                _logger.LogWarning("Tentativa não autorizada de excluir transação {TransacaoId} pelo usuário {UserId}", id, usuarioId);
                return RetornaErroProcessamento<bool>("Você não tem permissão para excluir essa transação!");
            }

            if (existing.Nature == TransactionNature.InvoiceSettlement)
                return RetornaErroProcessamento<bool>("Pagamentos de fatura não podem ser excluídos diretamente.");

            if (existing.Nature == TransactionNature.Transfer)
            {
                Transacao? counterpart = null;
                if (!string.IsNullOrWhiteSpace(existing.RelatedTransactionId))
                {
                    counterpart = await ExecuteAsync(
                        async () => await _repository.GetByIdAsync(existing.RelatedTransactionId, usuarioId));
                }

                return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    if (!string.IsNullOrWhiteSpace(existing.RelatedTransactionId))
                    {
                        existing.RelatedTransactionId = null;
                        if (!await ExecuteAsync(async () => await _repository.UpdateAsync(existing)))
                            return RetornaErroProcessamento<bool>("Falha ao desvincular transação da transferência!");
                    }

                    if (counterpart is not null)
                    {
                        if (!string.IsNullOrWhiteSpace(counterpart.RelatedTransactionId))
                        {
                            counterpart.RelatedTransactionId = null;
                            if (!await ExecuteAsync(async () => await _repository.UpdateAsync(counterpart)))
                                return RetornaErroProcessamento<bool>("Falha ao desvincular contraparte da transferência!");
                        }

                        if (!await ExecuteAsync(async () => await _repository.DeleteAsync(counterpart)))
                            return RetornaErroProcessamento<bool>("Falha ao excluir contraparte da transferência!");
                    }

                    if (!await ExecuteAsync(async () => await _repository.DeleteAsync(existing)))
                        return RetornaErroProcessamento<bool>("Houve um problema ao excluir a transferência!");

                    _logger.LogInformation(
                        "Transferência excluída atomicamente {TransacaoId} (contraparte: {CounterpartId}) para o usuário {UserId}",
                        existing.Id,
                        counterpart?.Id,
                        usuarioId);

                    return true;
                }));
            }

            if (existing.ParentTransactionId is not null && existing.Type == TransacaoType.Despesa)
            {
                _logger.LogWarning("Tentativa inválida de excluir parcela filha {TransacaoId} individualmente pelo usuário {UserId}", existing.Id, usuarioId);
                return RetornaErroProcessamento<bool>(
                    "Não é permitido excluir uma parcela individualmente. Exclua ou edite o parcelamento pela primeira parcela.");
            }

            List<Transacao> filhas = new();
            if (existing.ParentTransactionId is null)
            {
                filhas = await ExecuteAsync(
                    async () => await _repository.GetByParentTransactionId(existing.Id))
                    ?? new List<Transacao>();
            }

            var affectedInvoiceIds = filhas
                .Select(f => f.InvoiceId)
                .Append(existing.InvoiceId)
                .ToList();

            if (!await ValidarFaturasAbertasParaMutacaoAsync(affectedInvoiceIds, usuarioId))
                return false;

            return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var filhasRemovidas = 0;

                if (filhas.Count > 0)
                {
                    if (!await ExecuteAsync(async () => await _repository.RemoveRangeAsync(filhas)))
                    {
                        _logger.LogError("Falha ao excluir {Quantidade} transações filhas da transação {ParentTransactionId}", filhas.Count, existing.Id);
                        return RetornaErroProcessamento<bool>("Houve uma falha ao excluir as recorrências!");
                    }

                    filhasRemovidas = filhas.Count;
                }

                if (!await ExecuteAsync(async () => await _repository.DeleteAsync(existing)))
                {
                    _logger.LogError("Falha ao excluir transação {TransacaoId} para o usuário {UserId}", existing.Id, usuarioId);
                    return RetornaErroProcessamento<bool>("Houve um problema ao excluir a transação!");
                }

                await RecalcularFaturasAsync(affectedInvoiceIds, usuarioId);

                if (!string.IsNullOrWhiteSpace(existing.InstallmentPlanId) && _installmentPlanRepository is not null)
                {
                    var plan = await ExecuteAsync(async () =>
                        await _installmentPlanRepository.GetByIdAsync(existing.InstallmentPlanId, usuarioId, includeTransactions: true));
                    if (plan is not null && plan.Transactions.Count == 0)
                        await ExecuteAsync(async () => await _installmentPlanRepository.DeleteAsync(plan));
                }

                _logger.LogInformation(
                    "Transação excluída {TransacaoId} para o usuário {UserId} [Recorrente: {IsRecurring}, FilhasRemovidas: {Quantidade}]",
                    existing.Id,
                    usuarioId,
                    existing.IsRecurring,
                    filhasRemovidas);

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
                _logger.LogWarning("Validação de transação falhou para o usuário {UserId} [Tipo: {Tipo}, Erros: {QuantidadeErros}]", userId, candidato.Type, resultado.Errors.Count);
                RetornaSerieErrosProcessamento<Categoria>(
                    resultado.Errors.Select(e => e.ErrorMessage).Distinct());
                return null;
            }

            return await _categoryValidator.ValidateAsync(candidato.CategoriaId, userId, candidato.Type, categoriaAtualId);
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
