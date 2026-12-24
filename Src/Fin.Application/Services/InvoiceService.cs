using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class InvoiceService : BaseService, IInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICreditCardRepository _cardRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ICategoriaRepository _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICategoryValidator _categoryValidator;
    private readonly IWalletResolver _walletResolver;
    private readonly IInvoiceAllocationService _invoiceAllocation;

    public InvoiceService(
        IInvoiceRepository invoiceRepository,
        ICreditCardRepository cardRepository,
        IWalletRepository walletRepository,
        ITransacaoRepository transacaoRepository,
        ICategoriaRepository categoriaRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<InvoiceService>? logger = null,
        ICategoryValidator? categoryValidator = null,
        IWalletResolver? walletResolver = null,
        IInvoiceAllocationService? invoiceAllocation = null)
        : base(notificador, logger)
    {
        _invoiceRepository = invoiceRepository;
        _cardRepository = cardRepository;
        _transacaoRepository = transacaoRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
        _categoryValidator = categoryValidator ?? new CategoryValidator(categoriaRepository, notificador);
        _walletResolver = walletResolver ?? new WalletResolver(walletRepository, notificador);
        _invoiceAllocation = invoiceAllocation ?? new InvoiceAllocationService(cardRepository, invoiceRepository, notificador);
    }

    public async Task<InvoiceResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(id, userId, includeDetails: true, ct));
        if (invoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        return ToResponse(invoice);
    }

    public async Task<InvoiceResponse?> GetByCardAndCompetenceAsync(string cardId, string userId, string competence, CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(cardId, userId, asNoTracking: true, ct));
        if (card is null)
            return RetornaErroProcessamento<InvoiceResponse>("Cartão não encontrado!");

        var invoice = await ExecuteAsync(async () =>
            await _invoiceRepository.GetByCardAndCompetenceAsync(cardId, userId, competence, includeDetails: true, ct));

        if (invoice is null)
        {
            if (!TryParseCompetence(competence, out var year, out var month))
                return RetornaErroProcessamento<InvoiceResponse>("Competência inválida (use YYYY-MM)!");

            var cycle = BillingCycle.ForMonth(year, month, card.ClosingDay, card.DueDay);
            var virtualStatus = DateTime.UtcNow.Date > cycle.ClosingDate.Date
                ? InvoiceStatus.Closed
                : InvoiceStatus.Open;

            return new InvoiceResponse
            {
                Id = string.Empty,
                CreditCardId = card.Id,
                CreditCardName = card.Nickname ?? card.Name,
                Competence = cycle.Competence,
                ClosingDate = cycle.ClosingDate,
                DueDate = cycle.DueDate,
                Status = virtualStatus,
                TotalAmount = 0m,
                CarriedOverAmount = 0m,
                NetDueAmount = 0m,
                PaidAmount = 0m,
                RemainingBalance = 0m
            };
        }

        return ToResponse(invoice);
    }

    public async Task<InvoiceResponse?> PayAsync(string invoiceId, PayInvoiceRequest request, string userId, CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoiceId, userId, includeDetails: true, ct));
        if (invoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        if (invoice.RemainingBalance <= 0m)
            return RetornaErroProcessamento<InvoiceResponse>("Esta fatura já está totalmente paga!");

        if (request.Amount <= 0m || request.Amount > invoice.RemainingBalance)
            return RetornaErroProcessamento<InvoiceResponse>(
                $"O valor do pagamento deve estar entre 0,01 e o saldo restante da fatura ({invoice.RemainingBalance:F2})!");

        var requestedWalletId = string.IsNullOrWhiteSpace(request.WalletId)
            ? invoice.CreditCard?.DefaultWalletId
            : request.WalletId;

        if (string.IsNullOrWhiteSpace(requestedWalletId))
            return RetornaErroProcessamento<InvoiceResponse>("Carteira de pagamento não informada!");

        var resolvedWalletId = await _walletResolver.ResolveActiveWalletIdAsync(requestedWalletId, userId, requireResult: true, ct);
        if (string.IsNullOrWhiteSpace(resolvedWalletId))
            return null;

        // Categoria obrigatória no schema de Transacao: usa categoria da primeira compra da fatura ou primeira categoria de despesa do usuário
        var settlementCategoryId = invoice.Transactions.FirstOrDefault()?.CategoriaId;
        if (string.IsNullOrWhiteSpace(settlementCategoryId))
        {
            var userCategories = await ExecuteAsync(async () => await _categoriaRepository.GetAllAsync(userId));
            settlementCategoryId = userCategories?.FirstOrDefault(c => c.Type == TransacaoType.Despesa)?.Id
                                   ?? userCategories?.FirstOrDefault()?.Id;
        }

        if (string.IsNullOrWhiteSpace(settlementCategoryId))
            return RetornaErroProcessamento<InvoiceResponse>("Nenhuma categoria disponível para registrar liquidação da fatura!");

        if (!TryResolvePaymentDate(request.PaymentDate, DateTime.UtcNow, out var paidAt))
            return RetornaErroProcessamento<InvoiceResponse>("Data de pagamento inválida!");

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var cardLabel = invoice.CreditCard?.Nickname ?? invoice.CreditCard?.Name ?? "Cartão";
            var settlementTx = new Transacao
            {
                UserId = userId,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.InvoiceSettlement,
                Status = TransactionStatus.Settled,
                Origin = EntryOrigin.ManualWeb,
                Titulo = $"Pagamento Fatura {cardLabel} ({invoice.Competence})",
                Valor = request.Amount,
                CategoriaId = settlementCategoryId,
                WalletId = resolvedWalletId,
                DataMovimentacao = paidAt,
                Competence = Transacao.FormatCompetence(paidAt),
                IsRecurring = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddAsync(settlementTx)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao registrar saída na carteira!");

            var payment = new InvoicePayment
            {
                InvoiceId = invoice.Id,
                WalletId = resolvedWalletId,
                SettlementTransactionId = settlementTx.Id,
                Amount = request.Amount,
                PaidAt = paidAt
            };

            if (!await ExecuteAsync(async () => await _invoiceRepository.AddPaymentAsync(payment, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao registrar pagamento da fatura!");

            invoice.RegisterPayment(request.Amount);
            if (!await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(invoice, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao atualizar status da fatura!");

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? invoice);
        }));
    }

    public async Task<InvoiceResponse?> UpdatePaymentAsync(
        string invoiceId,
        string paymentId,
        UpdateInvoicePaymentRequest request,
        string userId,
        CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoiceId, userId, includeDetails: true, ct));
        if (invoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        var payment = invoice.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (payment is null)
            return RetornaErroProcessamento<InvoiceResponse>("Pagamento da fatura não encontrado!");

        var maxAllowed = invoice.RemainingBalance + payment.Amount;
        if (request.Amount <= 0m || request.Amount > maxAllowed)
            return RetornaErroProcessamento<InvoiceResponse>(
                $"O valor do pagamento deve estar entre 0,01 e o saldo disponível da fatura ({maxAllowed:F2})!");

        if (!TryResolvePaymentDate(request.PaymentDate, payment.PaidAt, out var paidAt))
            return RetornaErroProcessamento<InvoiceResponse>("Data de pagamento inválida!");

        var requestedWalletId = string.IsNullOrWhiteSpace(request.WalletId)
            ? payment.WalletId
            : request.WalletId;

        var resolvedWalletId = await _walletResolver.ResolveActiveWalletIdAsync(requestedWalletId, userId, requireResult: true, ct);
        if (string.IsNullOrWhiteSpace(resolvedWalletId))
            return null;

        var oldAmount = payment.Amount;
        var now = DateTime.UtcNow;

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var settlementTx = await ExecuteAsync(async () =>
                await _transacaoRepository.GetByIdAsync(payment.SettlementTransactionId, userId));

            if (settlementTx is not null && settlementTx.UserId != userId)
                return RetornaErroProcessamento<InvoiceResponse>("Você não tem permissão para alterar a transação vinculada a este pagamento!");

            payment.Amount = request.Amount;
            payment.PaidAt = paidAt;
            payment.WalletId = resolvedWalletId;

            if (!await ExecuteAsync(async () => await _invoiceRepository.UpdatePaymentAsync(payment, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao atualizar pagamento da fatura!");

            if (settlementTx is not null)
            {
                settlementTx.Valor = request.Amount;
                settlementTx.DataMovimentacao = paidAt;
                settlementTx.Competence = Transacao.FormatCompetence(paidAt);
                settlementTx.WalletId = resolvedWalletId;
                settlementTx.UpdatedAt = now;

                if (!await ExecuteAsync(async () => await _transacaoRepository.UpdateAsync(settlementTx)))
                    return RetornaErroProcessamento<InvoiceResponse>("Falha ao atualizar transação de liquidação da fatura!");
            }

            invoice.AdjustPayment(oldAmount, request.Amount, now);
            if (!await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(invoice, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao atualizar status da fatura!");

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? invoice);
        }));
    }

    public async Task<InvoiceResponse?> CancelPaymentAsync(
        string invoiceId,
        string paymentId,
        string userId,
        CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoiceId, userId, includeDetails: true, ct));
        if (invoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        var payment = invoice.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (payment is null)
            return RetornaErroProcessamento<InvoiceResponse>("Pagamento da fatura não encontrado!");

        var cancelledAmount = payment.Amount;
        var settlementTransactionId = payment.SettlementTransactionId;
        var now = DateTime.UtcNow;

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var settlementTx = await ExecuteAsync(async () =>
                await _transacaoRepository.GetByIdAsync(settlementTransactionId, userId));

            if (settlementTx is not null && settlementTx.UserId != userId)
                return RetornaErroProcessamento<InvoiceResponse>("Você não tem permissão para remover a transação vinculada a este pagamento!");

            // Remove payment first due to DeleteBehavior.Restrict on InvoicePayment.SettlementTransactionId
            if (!await ExecuteAsync(async () => await _invoiceRepository.RemovePaymentAsync(payment, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao remover pagamento da fatura!");

            if (settlementTx is not null)
            {
                if (!await ExecuteAsync(async () => await _transacaoRepository.DeleteAsync(settlementTx)))
                    return RetornaErroProcessamento<InvoiceResponse>("Falha ao remover transação de liquidação da fatura!");
            }

            invoice.AdjustPayment(cancelledAmount, 0m, now);
            if (!await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(invoice, ct)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao atualizar status da fatura!");

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? invoice);
        }));
    }

    public async Task<InvoiceResponse?> CarryOverRemainingBalanceAsync(string invoiceId, string userId, CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoiceId, userId, includeDetails: true, ct));
        if (invoice is null || invoice.CreditCard is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        if (invoice.RemainingBalance <= 0m)
            return RetornaErroProcessamento<InvoiceResponse>("Não há saldo remanescente para transportar!");

        if (!TryParseCompetence(invoice.Competence, out var year, out var month))
            return RetornaErroProcessamento<InvoiceResponse>("Competência da fatura inválida!");

        var currentCycle = BillingCycle.ForMonth(year, month, invoice.CreditCard.ClosingDay, invoice.CreditCard.DueDay);
        var nextCycle = currentCycle.NextCycle(invoice.CreditCard.ClosingDay, invoice.CreditCard.DueDay);

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var nextInvoice = await ExecuteAsync(async () =>
                await _invoiceRepository.GetOrCreateForCycleAsync(invoice.CreditCard, nextCycle, ct));

            var carried = invoice.ExtractCarryOverBalance();
            nextInvoice.ApplyCarryOver(carried);

            await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(invoice, ct));
            await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(nextInvoice, ct));

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(nextInvoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? nextInvoice);
        }));
    }

    public async Task<InvoiceResponse?> ApplyRefundAsync(string invoiceId, InvoiceRefundRequest request, string userId, CancellationToken ct = default)
    {
        var invoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoiceId, userId, includeDetails: true, ct));
        if (invoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura não encontrada!");

        if (invoice.Status == InvoiceStatus.Paid)
            return RetornaErroProcessamento<InvoiceResponse>("Não é possível lançar estorno em uma fatura já paga. Lance o estorno na fatura aberta atual.");

        var categoria = await _categoryValidator.ValidateAsync(request.CategoryId, userId, TransacaoType.Despesa, ct: ct);
        if (categoria is null)
            return null;

        var refundDate = request.RefundDate.HasValue
            ? DateTime.SpecifyKind(request.RefundDate.Value, DateTimeKind.Utc)
            : DateTime.UtcNow;

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var refundTx = new Transacao
            {
                UserId = userId,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.Refund,
                Status = TransactionStatus.Settled,
                Origin = EntryOrigin.ManualWeb,
                Titulo = request.Description.Trim(),
                Valor = request.Amount,
                CategoriaId = categoria.Id,
                InvoiceId = invoice.Id,
                DataMovimentacao = refundDate,
                Competence = invoice.Competence,
                IsRecurring = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            if (!await ExecuteAsync(async () => await _transacaoRepository.AddAsync(refundTx)))
                return RetornaErroProcessamento<InvoiceResponse>("Falha ao registrar estorno na fatura!");

            var items = await ExecuteAsync(async () => await _invoiceRepository.GetTransactionsByInvoiceIdAsync(invoice.Id, ct));
            invoice.RecalculateTotal(items);
            await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(invoice, ct));

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(invoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? invoice);
        }));
    }

    public async Task<InvoiceResponse?> AnticipateInstallmentsAsync(
        string targetOpenInvoiceId, AnticipateInstallmentsRequest request, string userId, CancellationToken ct = default)
    {
        var targetInvoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(targetOpenInvoiceId, userId, includeDetails: true, ct));
        if (targetInvoice is null)
            return RetornaErroProcessamento<InvoiceResponse>("Fatura de destino não encontrada!");

        if (targetInvoice.Status != InvoiceStatus.Open)
            return RetornaErroProcessamento<InvoiceResponse>("A antecipação só pode ser feita para uma fatura Aberta!");

        var transactions = await ExecuteAsync(async () =>
            await _invoiceRepository.GetTransactionsByIdsAsync(userId, request.TransactionIds, ct));

        if (transactions is null || transactions.Count == 0)
            return RetornaErroProcessamento<InvoiceResponse>("Nenhuma parcela válida selecionada para antecipação!");

        var affectedInvoiceIds = new HashSet<string>();
        foreach (var tx in transactions)
        {
            if (tx.Nature != TransactionNature.Expense || tx.Status == TransactionStatus.Cancelled)
                return RetornaErroProcessamento<InvoiceResponse>("Apenas parcelas de despesa ativas podem ser antecipadas!");

            if (string.IsNullOrWhiteSpace(tx.InvoiceId) || tx.InvoiceId == targetInvoice.Id)
                return RetornaErroProcessamento<InvoiceResponse>("Selecione apenas parcelas pertencentes a faturas futuras diferentes da fatura aberta!");

            affectedInvoiceIds.Add(tx.InvoiceId);
        }

        foreach (var sourceId in affectedInvoiceIds)
        {
            var sourceInvoice = await ExecuteAsync(async () =>
                await _invoiceRepository.GetByIdAsync(sourceId, userId, includeDetails: false, ct));

            if (sourceInvoice is null || sourceInvoice.CreditCardId != targetInvoice.CreditCardId)
                return RetornaErroProcessamento<InvoiceResponse>("Todas as parcelas antecipadas devem pertencer ao mesmo cartão de crédito!");

            if (sourceInvoice.Status != InvoiceStatus.Open)
                return RetornaErroProcessamento<InvoiceResponse>("Não é permitido antecipar parcelas de faturas já fechadas ou pagas!");

            if (string.CompareOrdinal(sourceInvoice.Competence, targetInvoice.Competence) <= 0)
                return RetornaErroProcessamento<InvoiceResponse>("Selecione apenas parcelas de faturas futuras em relação à fatura de destino!");
        }

        var totalAnticipated = transactions.Sum(t => t.Valor);
        if (request.DiscountAmount < 0m || request.DiscountAmount > totalAnticipated)
            return RetornaErroProcessamento<InvoiceResponse>("O desconto de antecipação não pode exceder o valor total das parcelas antecipadas!");

        string? validatedDiscountCategoryId = null;
        if (request.DiscountAmount > 0m)
        {
            var candidateCategoryId = !string.IsNullOrWhiteSpace(request.DiscountCategoryId)
                ? request.DiscountCategoryId
                : transactions[0].CategoriaId;

            var discountCat = await _categoryValidator.ValidateAsync(candidateCategoryId, userId, TransacaoType.Despesa, ct: ct);
            if (discountCat is null)
                return null;

            validatedDiscountCategoryId = discountCat.Id;
        }

        return await ExecuteAsync(() => _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            foreach (var tx in transactions)
            {
                tx.InvoiceId = targetInvoice.Id;
                tx.Competence = targetInvoice.Competence;
                tx.UpdatedAt = DateTime.UtcNow;
                await ExecuteAsync(async () => await _transacaoRepository.UpdateAsync(tx));
            }

            if (request.DiscountAmount > 0m && validatedDiscountCategoryId is not null)
            {
                var discountTx = new Transacao
                {
                    UserId = userId,
                    Type = TransacaoType.Despesa,
                    Nature = TransactionNature.Refund,
                    Status = TransactionStatus.Settled,
                    Origin = EntryOrigin.ManualWeb,
                    Titulo = "Desconto antecipação",
                    Valor = request.DiscountAmount,
                    CategoriaId = validatedDiscountCategoryId,
                    InvoiceId = targetInvoice.Id,
                    DataMovimentacao = DateTime.UtcNow,
                    Competence = targetInvoice.Competence,
                    IsRecurring = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await ExecuteAsync(async () => await _transacaoRepository.AddAsync(discountTx));
            }

            await _invoiceAllocation.RecalculateInvoicesAsync(affectedInvoiceIds.Append(targetInvoice.Id), userId, ct);

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(targetInvoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? targetInvoice);
        }));
    }

    private static bool TryResolvePaymentDate(DateTime? requestedDate, DateTime fallback, out DateTime resolved)
    {
        if (!requestedDate.HasValue)
        {
            resolved = fallback;
            return true;
        }

        if (requestedDate.Value == default)
        {
            resolved = default;
            return false;
        }

        resolved = DateTime.SpecifyKind(requestedDate.Value, DateTimeKind.Utc);
        return true;
    }

    private static bool TryParseCompetence(string competence, out int year, out int month)
    {
        year = 0;
        month = 0;
        if (string.IsNullOrWhiteSpace(competence))
            return false;

        var parts = competence.Split('-');
        return parts.Length == 2
               && int.TryParse(parts[0], out year)
               && int.TryParse(parts[1], out month)
               && month is >= 1 and <= 12;
    }

    private static InvoiceResponse ToResponse(Invoice invoice)
    {
        var activeItems = invoice.Transactions
            .Where(t => t.Status != TransactionStatus.Cancelled)
            .OrderByDescending(t => t.DataMovimentacao)
            .ToList();

        var byCategory = activeItems
            .GroupBy(t => new { t.CategoriaId, Name = t.Categoria?.Name ?? "Sem categoria" })
            .Select(g => new InvoiceCategorySummaryResponse
            {
                CategoryId = g.Key.CategoriaId,
                CategoryName = g.Key.Name,
                Amount = g.Sum(t => t.Nature == TransactionNature.Refund ? -t.Valor : t.Valor)
            })
            .OrderByDescending(c => c.Amount)
            .ToList();

        var effectiveStatus = invoice.Status;
        var today = DateTime.UtcNow.Date;
        if (effectiveStatus == InvoiceStatus.Open && today > invoice.ClosingDate.Date)
            effectiveStatus = InvoiceStatus.Closed;
        if (effectiveStatus == InvoiceStatus.Closed
            && today > invoice.DueDate.Date
            && invoice.RemainingBalance > 0m)
            effectiveStatus = InvoiceStatus.Overdue;

        return new InvoiceResponse
        {
            Id = invoice.Id,
            CreditCardId = invoice.CreditCardId,
            CreditCardName = invoice.CreditCard?.Nickname ?? invoice.CreditCard?.Name,
            Competence = invoice.Competence,
            ClosingDate = invoice.ClosingDate,
            DueDate = invoice.DueDate,
            Status = effectiveStatus,
            TotalAmount = invoice.TotalAmount,
            CarriedOverAmount = invoice.CarriedOverAmount,
            NetDueAmount = invoice.NetDueAmount,
            PaidAmount = invoice.PaidAmount,
            RemainingBalance = invoice.RemainingBalance,
            ByCategory = byCategory,
            Items = activeItems.Select(t => new InvoiceItemResponse
            {
                Id = t.Id,
                Title = t.Titulo,
                Amount = t.Valor,
                Nature = t.Nature,
                TransactionDate = t.DataMovimentacao,
                CategoryId = t.CategoriaId,
                CategoryName = t.Categoria?.Name,
                InstallmentCurrent = t.ParcelaAtual,
                InstallmentsTotal = t.Parcelas,
                InstallmentPlanId = t.InstallmentPlanId
            }).ToList(),
            Payments = invoice.Payments.Select(p => new InvoicePaymentResponse
            {
                Id = p.Id,
                WalletId = p.WalletId,
                Amount = p.Amount,
                PaidAt = p.PaidAt
            }).ToList()
        };
    }
}
