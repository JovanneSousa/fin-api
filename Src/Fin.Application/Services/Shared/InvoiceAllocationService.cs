using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services.Shared;

public class InvoiceAllocationService : BaseService, IInvoiceAllocationService
{
    private readonly ICreditCardRepository _creditCardRepository;
    private readonly IInvoiceRepository _invoiceRepository;

    public InvoiceAllocationService(
        ICreditCardRepository creditCardRepository,
        IInvoiceRepository invoiceRepository,
        INotificador notificador,
        ILogger<InvoiceAllocationService>? logger = null)
        : base(notificador, logger)
    {
        _creditCardRepository = creditCardRepository;
        _invoiceRepository = invoiceRepository;
    }

    public async Task<CreditCard?> ValidateActiveCardAsync(
        string creditCardId,
        string userId,
        CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () =>
            await _creditCardRepository.GetByIdAsync(creditCardId, userId, asNoTracking: true, ct));

        if (card is null || !card.IsActive)
            return RetornaErroProcessamento<CreditCard>("Cartão de crédito inválido ou inativo!");

        return card;
    }

    public async Task<IReadOnlyList<string>> AllocateSequentialAsync(
        CreditCard card,
        IReadOnlyList<Transacao> transactions,
        DateTime startDateUtc,
        CancellationToken ct = default)
    {
        var affectedIds = new List<string>(transactions.Count);
        if (transactions.Count == 0)
            return affectedIds;

        var cycle = BillingCycle.ResolveForPurchase(startDateUtc, card.ClosingDay, card.DueDay);
        for (var i = 0; i < transactions.Count; i++)
        {
            if (i > 0)
                cycle = cycle.NextCycle(card.ClosingDay, card.DueDay);

            var invoice = await ExecuteAsync(async () =>
                await _invoiceRepository.GetOrCreateForCycleAsync(card, cycle, ct));

            transactions[i].WalletId = null;
            transactions[i].InvoiceId = invoice.Id;
            transactions[i].Competence = cycle.Competence;
            transactions[i].Status = TransactionStatus.Settled;
            affectedIds.Add(invoice.Id);
        }

        return affectedIds.Distinct().ToList();
    }

    public async Task<bool> EnsureInvoicesOpenAsync(
        IEnumerable<string?> invoiceIds,
        string userId,
        string errorMessage = "Não é permitido alterar ou excluir lançamentos de uma fatura fechada ou paga.",
        CancellationToken ct = default)
    {
        var distinctIds = invoiceIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct()
            .ToList();

        foreach (var invId in distinctIds)
        {
            var inv = await ExecuteAsync(async () =>
                await _invoiceRepository.GetByIdAsync(invId, userId, includeDetails: false, ct));

            if (inv is not null && inv.Status != InvoiceStatus.Open)
            {
                RetornaErroProcessamento<bool>(errorMessage);
                return false;
            }
        }

        return true;
    }

    public async Task RecalculateInvoicesAsync(
        IEnumerable<string?> invoiceIds,
        string userId,
        CancellationToken ct = default)
    {
        var distinctIds = invoiceIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct()
            .ToList();

        foreach (var invId in distinctIds)
        {
            var inv = await ExecuteAsync(async () =>
                await _invoiceRepository.GetByIdAsync(invId, userId, includeDetails: false, ct));
            if (inv is null)
                continue;

            var items = await ExecuteAsync(async () =>
                await _invoiceRepository.GetTransactionsByInvoiceIdAsync(inv.Id, ct));
            inv.RecalculateTotal(items);
            await ExecuteAsync(async () => await _invoiceRepository.UpdateAsync(inv, ct));
        }
    }

    public async Task<Invoice?> ResolveRefundTargetInvoiceAsync(
        string originalInvoiceId,
        string userId,
        DateTime refundDateUtc,
        CancellationToken ct = default)
    {
        var origInvoice = await ExecuteAsync(async () =>
            await _invoiceRepository.GetByIdAsync(originalInvoiceId, userId, includeDetails: false, ct));

        if (origInvoice is null)
            return RetornaErroProcessamento<Invoice>("Fatura da transação original não encontrada!");

        if (origInvoice.Status == InvoiceStatus.Open)
            return origInvoice;

        var card = await ExecuteAsync(async () =>
            await _creditCardRepository.GetByIdAsync(origInvoice.CreditCardId, userId, asNoTracking: true, ct));
        if (card is null)
            return RetornaErroProcessamento<Invoice>("Cartão da fatura original não encontrado!");

        var openCycle = BillingCycle.ResolveForPurchase(refundDateUtc, card.ClosingDay, card.DueDay);
        return await ExecuteAsync(async () =>
            await _invoiceRepository.GetOrCreateForCycleAsync(card, openCycle, ct));
    }
}
