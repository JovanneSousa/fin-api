using Fin.Application.DTOs;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class InvoiceService : BaseService, IInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICreditCardRepository _cardRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ICategoriaRepository _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public InvoiceService(
        IInvoiceRepository invoiceRepository,
        ICreditCardRepository cardRepository,
        IWalletRepository walletRepository,
        ITransacaoRepository transacaoRepository,
        ICategoriaRepository categoriaRepository,
        IUnitOfWork unitOfWork,
        INotificador notificador,
        ILogger<InvoiceService>? logger = null)
        : base(notificador, logger)
    {
        _invoiceRepository = invoiceRepository;
        _cardRepository = cardRepository;
        _walletRepository = walletRepository;
        _transacaoRepository = transacaoRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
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
            return new InvoiceResponse
            {
                Id = string.Empty,
                CreditCardId = card.Id,
                CreditCardName = card.Nickname ?? card.Name,
                Competence = cycle.Competence,
                ClosingDate = cycle.ClosingDate,
                DueDate = cycle.DueDate,
                Status = InvoiceStatus.Open,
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

        var walletId = string.IsNullOrWhiteSpace(request.WalletId)
            ? invoice.CreditCard?.DefaultWalletId
            : request.WalletId;

        if (string.IsNullOrWhiteSpace(walletId))
            return RetornaErroProcessamento<InvoiceResponse>("Carteira de pagamento não informada!");

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(walletId, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<InvoiceResponse>("Carteira de pagamento inválida!");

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

        var paidAt = request.PaymentDate.HasValue
            ? DateTime.SpecifyKind(request.PaymentDate.Value, DateTimeKind.Utc)
            : DateTime.UtcNow;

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
                WalletId = wallet.Id,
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
                WalletId = wallet.Id,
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

        var categoria = await ExecuteAsync(async () => await _categoriaRepository.GetByIdAsync(request.CategoryId, userId, asNoTracking: true));
        if (categoria is null || (!categoria.IsDefault && categoria.UserId != userId))
            return RetornaErroProcessamento<InvoiceResponse>("Categoria inválida!");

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
            if (string.IsNullOrWhiteSpace(tx.InvoiceId) || tx.InvoiceId == targetInvoice.Id)
                return RetornaErroProcessamento<InvoiceResponse>("Selecione apenas parcelas pertencentes a faturas futuras diferentes da fatura aberta!");

            affectedInvoiceIds.Add(tx.InvoiceId);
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

            if (request.DiscountAmount > 0m)
            {
                var discountCategoryId = !string.IsNullOrWhiteSpace(request.DiscountCategoryId)
                    ? request.DiscountCategoryId
                    : transactions[0].CategoriaId;

                var discountTx = new Transacao
                {
                    UserId = userId,
                    Type = TransacaoType.Despesa,
                    Nature = TransactionNature.Refund,
                    Status = TransactionStatus.Settled,
                    Origin = EntryOrigin.ManualWeb,
                    Titulo = "Desconto antecipação",
                    Valor = request.DiscountAmount,
                    CategoriaId = discountCategoryId,
                    InvoiceId = targetInvoice.Id,
                    DataMovimentacao = DateTime.UtcNow,
                    Competence = targetInvoice.Competence,
                    IsRecurring = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await ExecuteAsync(async () => await _transacaoRepository.AddAsync(discountTx));
            }

            // Recalculate source invoices
            foreach (var sourceId in affectedInvoiceIds)
            {
                var sourceInvoice = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(sourceId, userId, includeDetails: false, ct));
                if (sourceInvoice is not null)
                {
                    var sourceItems = await ExecuteAsync(async () => await _invoiceRepository.GetTransactionsByInvoiceIdAsync(sourceId, ct));
                    sourceInvoice.RecalculateTotal(sourceItems);
                    await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(sourceInvoice, ct));
                }
            }

            // Recalculate target open invoice
            var targetItems = await ExecuteAsync(async () => await _invoiceRepository.GetTransactionsByInvoiceIdAsync(targetInvoice.Id, ct));
            targetInvoice.RecalculateTotal(targetItems);
            await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(targetInvoice, ct));

            var reloaded = await ExecuteAsync(async () => await _invoiceRepository.GetByIdAsync(targetInvoice.Id, userId, includeDetails: true, ct));
            return ToResponse(reloaded ?? targetInvoice);
        }));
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

        return new InvoiceResponse
        {
            Id = invoice.Id,
            CreditCardId = invoice.CreditCardId,
            CreditCardName = invoice.CreditCard?.Nickname ?? invoice.CreditCard?.Name,
            Competence = invoice.Competence,
            ClosingDate = invoice.ClosingDate,
            DueDate = invoice.DueDate,
            Status = invoice.Status,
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
