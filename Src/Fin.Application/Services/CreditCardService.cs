using Fin.Application.DTOs;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.Application.Notificacoes;
using Fin.Domain.Models;
using Fin.Domain.Services;
using Fin.Domain.Validations;
using Fin.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Fin.Application.Services;

public class CreditCardService : BaseService, ICreditCardService
{
    private readonly ICreditCardRepository _cardRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IWalletRepository _walletRepository;

    public CreditCardService(
        ICreditCardRepository cardRepository,
        IInvoiceRepository invoiceRepository,
        IWalletRepository walletRepository,
        INotificador notificador,
        ILogger<CreditCardService>? logger = null)
        : base(notificador, logger)
    {
        _cardRepository = cardRepository;
        _invoiceRepository = invoiceRepository;
        _walletRepository = walletRepository;
    }

    public async Task<IReadOnlyList<CreditCardResponse>> ListAsync(string userId, CancellationToken ct = default)
    {
        var cards = await ExecuteAsync(async () => await _cardRepository.GetActiveByUserIdAsync(userId, ct));
        if (cards is null)
            return Array.Empty<CreditCardResponse>();

        return await MapCardsWithSummaryAsync(cards, userId, ct);
    }

    public async Task<IReadOnlyList<CreditCardResponse>> ResolveAsync(string userId, string query, CancellationToken ct = default)
    {
        var normalized = TextNormalizer.Normalize(query);
        if (string.IsNullOrWhiteSpace(normalized))
            return await ListAsync(userId, ct);

        var cards = await ExecuteAsync(async () => await _cardRepository.SearchByNameOrNicknameAsync(userId, normalized, ct));
        if (cards is null)
            return Array.Empty<CreditCardResponse>();

        return await MapCardsWithSummaryAsync(cards, userId, ct);
    }

    public async Task<CreditCardResponse?> GetByIdAsync(string id, string userId, CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(id, userId, asNoTracking: true, ct));
        if (card is null)
            return RetornaErroProcessamento<CreditCardResponse>("Cartão não encontrado!");

        var list = await MapCardsWithSummaryAsync(new[] { card }, userId, ct);
        return list.FirstOrDefault();
    }

    public async Task<CreditCardResponse?> CreateAsync(CreateCreditCardRequest request, string userId, CancellationToken ct = default)
    {
        var walletId = await ResolveDefaultWalletIdAsync(request.DefaultWalletId, userId, ct);
        if (walletId is null)
            return null;

        var now = DateTime.UtcNow;
        var card = new CreditCard
        {
            UserId = userId,
            Brand = request.Brand,
            LastFourDigits = string.IsNullOrWhiteSpace(request.LastFourDigits) ? null : request.LastFourDigits.Trim(),
            CreditLimit = request.CreditLimit,
            ClosingDay = request.ClosingDay,
            DueDay = request.DueDay,
            DefaultWalletId = walletId,
            CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim(),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        card.UpdateNames(request.Name, request.Nickname);

        if (!ExecutarValidacao(new CreditCardValidation(), card))
            return null;

        if (!await ExecuteAsync(async () => await _cardRepository.AddAsync(card, ct)))
            return RetornaErroProcessamento<CreditCardResponse>("Falha ao criar cartão de crédito!");

        var reloaded = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(card.Id, userId, asNoTracking: true, ct));
        var list = await MapCardsWithSummaryAsync(new[] { reloaded ?? card }, userId, ct);
        return list.FirstOrDefault();
    }

    public async Task<CreditCardResponse?> UpdateAsync(string id, UpdateCreditCardRequest request, string userId, CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (card is null)
            return RetornaErroProcessamento<CreditCardResponse>("Cartão não encontrado!");

        var walletId = await ResolveDefaultWalletIdAsync(request.DefaultWalletId ?? card.DefaultWalletId, userId, ct);
        if (walletId is null)
            return null;

        card.UpdateNames(request.Name, request.Nickname);
        card.Brand = request.Brand;
        card.LastFourDigits = string.IsNullOrWhiteSpace(request.LastFourDigits) ? null : request.LastFourDigits.Trim();
        card.CreditLimit = request.CreditLimit;
        card.ClosingDay = request.ClosingDay;
        card.DueDay = request.DueDay;
        card.DefaultWalletId = walletId;
        card.CorId = string.IsNullOrWhiteSpace(request.CorId) ? null : request.CorId.Trim();
        card.UpdatedAt = DateTime.UtcNow;

        if (!ExecutarValidacao(new CreditCardValidation(), card))
            return null;

        if (!await ExecuteAsync(async () => await _cardRepository.UpdateAsync(card, ct)))
            return RetornaErroProcessamento<CreditCardResponse>("Falha ao atualizar cartão de crédito!");

        var reloaded = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(card.Id, userId, asNoTracking: true, ct));
        var list = await MapCardsWithSummaryAsync(new[] { reloaded ?? card }, userId, ct);
        return list.FirstOrDefault();
    }

    public async Task<bool> ArchiveAsync(string id, string userId, CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(id, userId, asNoTracking: false, ct));
        if (card is null)
            return RetornaErroProcessamento<bool>("Cartão não encontrado!");

        card.Archive();
        if (!await ExecuteAsync(async () => await _cardRepository.UpdateAsync(card, ct)))
            return RetornaErroProcessamento<bool>("Falha ao arquivar cartão de crédito!");

        return true;
    }

    public async Task<IReadOnlyList<InvoiceTimelineItemResponse>> GetTimelineAsync(string cardId, string userId, CancellationToken ct = default)
    {
        var card = await ExecuteAsync(async () => await _cardRepository.GetByIdAsync(cardId, userId, asNoTracking: true, ct));
        if (card is null)
            return RetornaErroProcessamento<IReadOnlyList<InvoiceTimelineItemResponse>>("Cartão não encontrado!")
                   ?? Array.Empty<InvoiceTimelineItemResponse>();

        var invoices = await ExecuteAsync(async () => await _invoiceRepository.GetTimelineByCardAsync(cardId, userId, ct));
        if (invoices is null)
            return Array.Empty<InvoiceTimelineItemResponse>();

        return invoices.Select(i => new InvoiceTimelineItemResponse
        {
            Id = i.Id,
            Competence = i.Competence,
            ClosingDate = i.ClosingDate,
            DueDate = i.DueDate,
            Status = i.Status,
            TotalAmount = i.TotalAmount,
            CarriedOverAmount = i.CarriedOverAmount,
            PaidAmount = i.PaidAmount,
            RemainingBalance = i.RemainingBalance
        }).ToList();
    }

    private async Task<string?> ResolveDefaultWalletIdAsync(string? requestedWalletId, string userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(requestedWalletId))
        {
            await ExecuteAsync(async () => await _walletRepository.EnsureDefaultWalletAsync(userId, ct));
            var defaultWallet = await ExecuteAsync(async () => await _walletRepository.GetDefaultByUserIdAsync(userId, asNoTracking: true, ct));
            if (defaultWallet is null)
                return RetornaErroProcessamento<string>("Carteira padrão não encontrada!");
            return defaultWallet.Id;
        }

        var wallet = await ExecuteAsync(async () => await _walletRepository.GetByIdAsync(requestedWalletId, userId, asNoTracking: true, ct));
        if (wallet is null || !wallet.IsActive)
            return RetornaErroProcessamento<string>("Carteira padrão inválida!");

        return wallet.Id;
    }

    private async Task<IReadOnlyList<CreditCardResponse>> MapCardsWithSummaryAsync(
        IReadOnlyList<CreditCard> cards, string userId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var responses = new List<CreditCardResponse>(cards.Count);

        foreach (var card in cards)
        {
            var committed = await ExecuteAsync(async () => await _cardRepository.GetCommittedLimitAsync(card.Id, ct));
            var currentCycle = BillingCycle.ResolveForPurchase(now, card.ClosingDay, card.DueDay);
            var currentInvoice = await ExecuteAsync(async () =>
                await _invoiceRepository.GetByCardAndCompetenceAsync(card.Id, userId, currentCycle.Competence, includeDetails: false, ct));

            responses.Add(new CreditCardResponse
            {
                Id = card.Id,
                Name = card.Name,
                Nickname = card.Nickname,
                Brand = card.Brand,
                LastFourDigits = card.LastFourDigits,
                CreditLimit = card.CreditLimit,
                CommittedLimit = committed,
                AvailableLimit = card.CalculateAvailableLimit(committed),
                ClosingDay = card.ClosingDay,
                DueDay = card.DueDay,
                BestPurchaseDay = card.GetBestPurchaseDay(),
                DefaultWalletId = card.DefaultWalletId,
                DefaultWalletName = card.DefaultWallet?.Name,
                CorId = card.CorId,
                ColorHex = card.Cor?.Url,
                IsActive = card.IsActive,
                CurrentInvoiceId = currentInvoice?.Id,
                CurrentInvoiceCompetence = currentCycle.Competence,
                CurrentInvoiceAmount = currentInvoice?.RemainingBalance ?? 0m
            });
        }

        return responses;
    }
}
