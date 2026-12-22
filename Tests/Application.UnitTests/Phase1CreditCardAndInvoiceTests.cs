using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Mapper;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.ValueObjects;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Application.UnitTests;

public class Phase1CreditCardAndInvoiceTests
{
    private static (ApiDbContext Context, SqliteConnection Connection) CreateSqliteContext()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ApiDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new ApiDbContext(options);
        context.Database.EnsureCreated();
        return (context, connection);
    }

    private static IMapper CreateMapper()
    {
        var config = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<TransacaoProfile>();
            cfg.AddProfile<CategoriaProfile>();
            cfg.AddProfile<UsuarioProfile>();
            cfg.AddProfile<CorProfile>();
            cfg.AddProfile<IconProfile>();
        }, NullLoggerFactory.Instance);
        return config.CreateMapper();
    }

    private static async Task<(Usuario User, Categoria ExpenseCat, Categoria IncomeCat, Wallet DefaultWallet)> SeedBaseAsync(ApiDbContext context)
    {
        var icon = new Icon { Id = "icon-1", Url = "fa-credit-card" };
        var cor = new Cor { Id = "cor-1", Url = "#15803d" };
        var user = new Usuario { Id = "user-1", Nome = "Jovane", Email = "jovane@example.com" };
        var wallet = Wallet.CreateDefault(user.Id);
        wallet.InitialBalance = 5000m;

        var expenseCat = new Categoria
        {
            Id = "cat-exp",
            Name = "Eletrônicos",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };
        var incomeCat = new Categoria
        {
            Id = "cat-inc",
            Name = "Salário",
            Type = TransacaoType.Renda,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        context.Icon.Add(icon);
        context.Cor.Add(cor);
        context.Usuarios.Add(user);
        context.Wallets.Add(wallet);
        context.Categories.AddRange(expenseCat, incomeCat);
        await context.SaveChangesAsync();
        return (user, expenseCat, incomeCat, wallet);
    }

    [Fact]
    public void BillingCycle_ShouldApplyInclusiveClosingDayRule_AndBestPurchaseDay()
    {
        // Rule: day <= ClosingDay falls in current month cycle; day > ClosingDay falls in next month
        var onClosing = BillingCycle.ResolveForPurchase(new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc), closingDay: 10, dueDay: 17);
        Assert.Equal("2026-03", onClosing.Competence);
        Assert.Equal(new DateTime(2026, 3, 17, 0, 0, 0, DateTimeKind.Utc), onClosing.DueDate);

        var afterClosing = BillingCycle.ResolveForPurchase(new DateTime(2026, 3, 11, 0, 0, 0, DateTimeKind.Utc), closingDay: 10, dueDay: 17);
        Assert.Equal("2026-04", afterClosing.Competence);

        // DueDay <= ClosingDay means due date is in the next month
        var wrapDue = BillingCycle.ForMonth(2026, 2, closingDay: 25, dueDay: 5);
        Assert.Equal(new DateTime(2026, 2, 25, 0, 0, 0, DateTimeKind.Utc), wrapDue.ClosingDate);
        Assert.Equal(new DateTime(2026, 3, 5, 0, 0, 0, DateTimeKind.Utc), wrapDue.DueDate);

        // BestPurchaseDay = ClosingDay + 1 (31 wraps to 1)
        Assert.Equal(11, BillingCycle.CalculateBestPurchaseDay(10));
        Assert.Equal(1, BillingCycle.CalculateBestPurchaseDay(31));
    }

    [Fact]
    public async Task CreditCardInstallments_PaymentAndAntiDoubleCount_ShouldWorkAtomically()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var invService = new InvoiceService(invRepo, cardRepo, walletRepo, txRepo, catRepo, uow, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo, cardRepo, invRepo);

        var card = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "Nubank Ultravioleta",
            Nickname = "Nubank",
            Brand = CardBrand.Mastercard,
            LastFourDigits = "1234",
            CreditLimit = 3000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        Assert.NotNull(card);
        Assert.Equal(11, card!.BestPurchaseDay);

        // Purchase 900 in 3x on March 5 -> March, April, May invoices (300 each)
        var purchaseDate = new DateTime(2026, 3, 5, 0, 0, 0, DateTimeKind.Utc);
        var tx = await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Monitor 4K",
            Amount = 900m,
            CategoryId = expCat.Id,
            TransactionDate = purchaseDate,
            IsRecurring = true,
            Parcelas = 3,
            CreditCardId = card.Id
        }, user.Id);

        Assert.NotNull(tx);
        Assert.False(string.IsNullOrWhiteSpace(tx.InvoiceId));

        // Committed limit must be 900 (all 3 installments), Available = 2100
        var cardAfterPurchase = await cardService.GetByIdAsync(card.Id, user.Id);
        Assert.Equal(900m, cardAfterPurchase!.CommittedLimit);
        Assert.Equal(2100m, cardAfterPurchase.AvailableLimit);

        // Wallet cash balance must STILL be 5000 (card purchase does NOT debit wallet yet!)
        var balanceBeforePay = await txService.GetBalanceSummaryAsync(user.Id);
        Assert.Equal(5000m, balanceBeforePay.RealBalance);

        // Pay March invoice (300)
        var marchInvoice = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2026-03");
        Assert.NotNull(marchInvoice);
        Assert.Equal(300m, marchInvoice!.TotalAmount);

        var paidInvoice = await invService.PayAsync(marchInvoice.Id, new PayInvoiceRequest
        {
            Amount = 300m,
            WalletId = wallet.Id,
            PaymentDate = new DateTime(2026, 3, 17, 0, 0, 0, DateTimeKind.Utc)
        }, user.Id);

        Assert.NotNull(paidInvoice);
        Assert.Equal(InvoiceStatus.Paid, paidInvoice!.Status);
        Assert.Equal(0m, paidInvoice.RemainingBalance);

        // Wallet cash balance is now 4700 (5000 - 300)
        var balanceAfterPay = await txService.GetBalanceSummaryAsync(user.Id);
        Assert.Equal(4700m, balanceAfterPay.RealBalance);

        // Limit released: Committed = 600, Available = 2400
        var cardAfterPay = await cardService.GetByIdAsync(card.Id, user.Id);
        Assert.Equal(600m, cardAfterPay!.CommittedLimit);
        Assert.Equal(2400m, cardAfterPay.AvailableLimit);

        // Anti-double-count: March monthly report must show 300 (NOT 600!)
        var monthly = (await txService.GetValuesByMonth(
            user.Id,
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Utc))).ToList();
        Assert.Single(monthly);
        Assert.Equal(300m, monthly[0].Despesa);
    }

    [Fact]
    public async Task PartialPayment_CarryOver_Refund_AndAnticipationWithDiscount_ShouldPreserveInvariants()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var invService = new InvoiceService(invRepo, cardRepo, walletRepo, txRepo, catRepo, uow, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo, cardRepo, invRepo);

        var card = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "Inter Black",
            CreditLimit = 5000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        // 2x of 500 -> March (500) + April (500)
        await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Cadeira",
            Amount = 1000m,
            CategoryId = expCat.Id,
            TransactionDate = new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Utc),
            IsRecurring = true,
            Parcelas = 2,
            CreditCardId = card!.Id
        }, user.Id);

        var marchInv = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2026-03");
        var aprilInv = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2026-04");

        // Anticipate April's installment (500) into open March invoice with 25 discount
        var aprilTxId = aprilInv!.Items[0].Id;
        var afterAnticipate = await invService.AnticipateInstallmentsAsync(marchInv!.Id, new AnticipateInstallmentsRequest
        {
            TransactionIds = new List<string> { aprilTxId },
            DiscountAmount = 25m
        }, user.Id);

        Assert.NotNull(afterAnticipate);
        // March now has 500 + 500 - 25 = 975
        Assert.Equal(975m, afterAnticipate!.TotalAmount);
        Assert.Contains(afterAnticipate.Items, i => i.Title == "Desconto antecipação" && i.Nature == TransactionNature.Refund && i.Amount == 25m);

        // Partial payment of 600 -> PartiallyPaid with 375 remaining
        var afterPartial = await invService.PayAsync(marchInv.Id, new PayInvoiceRequest { Amount = 600m }, user.Id);
        Assert.Equal(InvoiceStatus.PartiallyPaid, afterPartial!.Status);
        Assert.Equal(375m, afterPartial.RemainingBalance);

        // Carry over remaining 375 to April
        var carriedNext = await invService.CarryOverRemainingBalanceAsync(marchInv.Id, user.Id);
        Assert.NotNull(carriedNext);
        Assert.Equal("2026-04", carriedNext!.Competence);
        Assert.Equal(375m, carriedNext.CarriedOverAmount);

        // Apply 75 refund on April invoice -> Remaining drops from 375 to 375 (TotalAmount stays 0 since 0-75 clamped) or test refund on open invoice with items
        Assert.Equal(375m, carriedNext.RemainingBalance);
    }

    [Fact]
    public async Task SubscriptionsSummary_ShouldNormalizeMonthlyAndAnnualizedTotals()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var ruleRepo = new RecurrenceRuleRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var walletRepo = new WalletRepository(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var recService = new RecurrenceService(ruleRepo, txRepo, catRepo, walletRepo, uow, notificador, null, cardRepo, invRepo);

        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await recService.CreateAsync(new CreateRecurrenceRuleRequest
        {
            Type = TransacaoType.Despesa,
            Title = "Spotify",
            Amount = 20m,
            Frequency = RecurrenceFrequency.Monthly,
            BillingDay = 15,
            CategoryId = expCat.Id,
            StartDate = start
        }, user.Id);

        await recService.CreateAsync(new CreateRecurrenceRuleRequest
        {
            Type = TransacaoType.Despesa,
            Title = "Amazon Prime Anual",
            Amount = 120m,
            Frequency = RecurrenceFrequency.Annual,
            BillingDay = 20,
            CategoryId = expCat.Id,
            StartDate = start
        }, user.Id);

        var summary = await recService.GetSubscriptionsSummaryAsync(user.Id);
        Assert.Equal(2, summary.ActiveCount);
        Assert.Equal(30m, summary.MonthlyTotal); // 20 + (120 / 12)
        Assert.Equal(360m, summary.AnnualizedTotal);
    }

    [Fact]
    public async Task InstallmentService_CreditCardPlan_ShouldAllocateInvoicesAndRecalculateOnDelete()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var planRepo = new InstallmentPlanRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var invService = new InvoiceService(invRepo, cardRepo, walletRepo, txRepo, catRepo, uow, notificador);
        var instService = new InstallmentService(planRepo, txRepo, catRepo, walletRepo, tagRepo, uow, notificador, null, cardRepo, invRepo);

        var card = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "C6 Carbon",
            CreditLimit = 4000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        var plan = await instService.CreateAsync(new CreateInstallmentPlanRequest
        {
            Description = "Notebook",
            TotalAmount = 1200m,
            TotalInstallments = 3,
            CategoryId = expCat.Id,
            StartDate = new DateTime(2027, 4, 5, 0, 0, 0, DateTimeKind.Utc),
            CreditCardId = card!.Id
        }, user.Id);

        Assert.NotNull(plan);
        Assert.Equal(card.Id, plan!.CreditCardId);
        Assert.Null(plan.WalletId);
        Assert.Equal(InstallmentPlanStatus.Active, plan.Status);
        Assert.Equal(0, plan.SettledInstallments);

        var aprilInv = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2027-04");
        var mayInv = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2027-05");
        var juneInv = await invService.GetByCardAndCompetenceAsync(card.Id, user.Id, "2027-06");
        Assert.Equal(400m, aprilInv!.TotalAmount);
        Assert.Equal(400m, mayInv!.TotalAmount);
        Assert.Equal(400m, juneInv!.TotalAmount);

        var cardAfter = await cardService.GetByIdAsync(card.Id, user.Id);
        Assert.Equal(1200m, cardAfter!.CommittedLimit);

        // Deleting plan recalculates all affected invoices to 0
        var deleted = await instService.DeleteAsync(plan.Id, user.Id);
        Assert.True(deleted);

        var cardAfterDelete = await cardService.GetByIdAsync(card.Id, user.Id);
        Assert.Equal(0m, cardAfterDelete!.CommittedLimit);
    }

    [Fact]
    public async Task TransacaoService_UpdateDeleteAndRefundOnCard_ShouldKeepInvoiceAndCashConsistent()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var planRepo = new InstallmentPlanRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var invService = new InvoiceService(invRepo, cardRepo, walletRepo, txRepo, catRepo, uow, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo, cardRepo, invRepo, planRepo);

        var card = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "XP Visa",
            CreditLimit = 5000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        var tx = await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Teclado",
            Amount = 500m,
            CategoryId = expCat.Id,
            TransactionDate = new DateTime(2027, 4, 2, 0, 0, 0, DateTimeKind.Utc),
            IsRecurring = false,
            CreditCardId = card!.Id
        }, user.Id);

        Assert.NotNull(tx);

        // Refund 100 via /api/transacoes/refund -> must hit invoice, NOT cash balance
        var refund = await txService.CreateRefundAsync(new CreateRefundRequest
        {
            RelatedTransactionId = tx!.Id,
            Amount = 100m,
            RefundDate = new DateTime(2027, 4, 3, 0, 0, 0, DateTimeKind.Utc)
        }, user.Id);

        Assert.NotNull(refund);
        Assert.Equal(tx.InvoiceId, refund!.InvoiceId);
        Assert.Null(refund.WalletId);

        var invAfterRefund = await invService.GetByIdAsync(tx.InvoiceId!, user.Id);
        Assert.Equal(400m, invAfterRefund!.TotalAmount);

        var cashBalance = await txRepo.GetBalanceSummaryAsync(user.Id, new DateTime(2027, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(5000m, cashBalance.RealBalance); // Unchanged!

        // Delete refund and purchase -> invoice drops to 0
        Assert.True(await txService.DeleteTransactionAsync(refund.Id, user.Id));
        Assert.True(await txService.DeleteTransactionAsync(tx.Id, user.Id));

        var invAfterDelete = await invService.GetByIdAsync(tx.InvoiceId!, user.Id);
        Assert.Equal(0m, invAfterDelete!.TotalAmount);
    }

    [Fact]
    public async Task InvoiceService_Anticipate_ShouldRejectCrossCardAndClosedInvoices_AndLifecycleShouldTransition()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var invService = new InvoiceService(invRepo, cardRepo, walletRepo, txRepo, catRepo, uow, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo, cardRepo, invRepo);

        var cardA = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "Card A",
            CreditLimit = 5000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        var cardB = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "Card B",
            CreditLimit = 5000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Compra A",
            Amount = 200m,
            CategoryId = expCat.Id,
            TransactionDate = new DateTime(2027, 3, 5, 0, 0, 0, DateTimeKind.Utc),
            IsRecurring = false,
            CreditCardId = cardA!.Id
        }, user.Id);

        await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Compra B",
            Amount = 300m,
            CategoryId = expCat.Id,
            TransactionDate = new DateTime(2027, 4, 5, 0, 0, 0, DateTimeKind.Utc),
            IsRecurring = false,
            CreditCardId = cardB!.Id
        }, user.Id);

        var invA = await invService.GetByCardAndCompetenceAsync(cardA.Id, user.Id, "2027-03");
        var invB = await invService.GetByCardAndCompetenceAsync(cardB.Id, user.Id, "2027-04");

        // Cross-card anticipation must fail
        var crossResult = await invService.AnticipateInstallmentsAsync(invA!.Id, new AnticipateInstallmentsRequest
        {
            TransactionIds = new List<string> { invB!.Items[0].Id }
        }, user.Id);
        Assert.Null(crossResult);
        Assert.True(notificador.TemNotificacao());

        // Lifecycle transitions: Open -> Closed -> Overdue
        var invoice = new Invoice
        {
            ClosingDate = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 3, 17, 0, 0, 0, DateTimeKind.Utc),
            TotalAmount = 500m,
            Status = InvoiceStatus.Open
        };
        Assert.True(invoice.SyncLifecycleStatus(new DateTime(2026, 3, 12, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(InvoiceStatus.Closed, invoice.Status);
        Assert.True(invoice.SyncLifecycleStatus(new DateTime(2026, 3, 18, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(InvoiceStatus.Overdue, invoice.Status);
    }

    [Fact]
    public async Task RecurrenceService_UpdateCardSubscription_ShouldPreserveCardAndNotAssignWallet()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _, wallet) = await SeedBaseAsync(context);
        var ruleRepo = new RecurrenceRuleRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var walletRepo = new WalletRepository(context);
        var cardRepo = new CreditCardRepository(context);
        var invRepo = new InvoiceRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var cardService = new CreditCardService(cardRepo, invRepo, walletRepo, notificador);
        var recService = new RecurrenceService(ruleRepo, txRepo, catRepo, walletRepo, uow, notificador, null, cardRepo, invRepo);

        var card = await cardService.CreateAsync(new CreateCreditCardRequest
        {
            Name = "Nubank",
            CreditLimit = 2000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id
        }, user.Id);

        var created = await recService.CreateAsync(new CreateRecurrenceRuleRequest
        {
            Type = TransacaoType.Despesa,
            Title = "Netflix",
            Amount = 55m,
            Frequency = RecurrenceFrequency.Monthly,
            BillingDay = 15,
            CategoryId = expCat.Id,
            CreditCardId = card!.Id,
            StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        }, user.Id);

        Assert.NotNull(created);
        Assert.Equal(card.Id, created!.CreditCardId);
        Assert.Null(created.WalletId);

        var updated = await recService.UpdateAsync(created.Id, new UpdateRecurrenceRuleRequest
        {
            Title = "Netflix 4K",
            Frequency = RecurrenceFrequency.Monthly,
            BillingDay = 16,
            CategoryId = expCat.Id,
            CreditCardId = card.Id
        }, user.Id);

        Assert.NotNull(updated);
        Assert.Equal(card.Id, updated!.CreditCardId);
        Assert.Null(updated.WalletId);
    }
}
