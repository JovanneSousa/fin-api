using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces;
using Fin.Application.Mapper;
using Fin.Application.Notificacoes;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Domain.Services;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Application.UnitTests;

public class Phase0DomainAndServicesTests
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

    private static async Task<(Usuario User, Categoria ExpenseCat, Categoria IncomeCat)> SeedBaseAsync(ApiDbContext context)
    {
        var icon = new Icon { Id = "icon-1", Url = "fa-wallet" };
        var cor = new Cor { Id = "cor-1", Url = "#10b981" };
        var user = new Usuario { Id = "user-1", Nome = "Jovane", Email = "jovane@example.com" };
        var expenseCat = new Categoria
        {
            Id = "cat-exp",
            Name = "Alimentação",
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
        context.Categories.AddRange(expenseCat, incomeCat);
        await context.SaveChangesAsync();
        return (user, expenseCat, incomeCat);
    }

    [Fact]
    public void BusinessDayCalculator_ShouldResolveFixedNthAndLastBusinessDay()
    {
        // February 2026 has 28 days (Feb 28 is Saturday -> last business day is Feb 27)
        var fixedClamped = BusinessDayCalculator.ResolveBillingDate(2026, 2, RecurrenceDayRule.FixedDay, 31);
        Assert.Equal(new DateTime(2026, 2, 28, 0, 0, 0, DateTimeKind.Utc), fixedClamped);

        var lastBiz = BusinessDayCalculator.ResolveBillingDate(2026, 2, RecurrenceDayRule.LastBusinessDay, 1);
        Assert.Equal(new DateTime(2026, 2, 27, 0, 0, 0, DateTimeKind.Utc), lastBiz);

        // Feb 2026: 1=Sun, 2=Mon(1st), 3=Tue(2nd), 4=Wed(3rd), 5=Thu(4th), 6=Fri(5th)
        var fifthBiz = BusinessDayCalculator.ResolveBillingDate(2026, 2, RecurrenceDayRule.NthBusinessDay, 5);
        Assert.Equal(new DateTime(2026, 2, 6, 0, 0, 0, DateTimeKind.Utc), fifthBiz);
    }

    [Fact]
    public async Task WalletAndBalanceSummary_ShouldSeparateRealAndProjectedAndIgnoreCancelled()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, incCat) = await SeedBaseAsync(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var uow = new UnitOfWork(context, new Notificador());
        var notificador = new Notificador();
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo);

        var today = DateTime.UtcNow.Date;

        // Settled income: +1000
        var inc = await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Renda,
            Description = "Salário",
            Amount = 1000m,
            CategoryId = incCat.Id,
            TransactionDate = today,
            IsRecurring = false,
            Status = TransactionStatus.Settled
        }, user.Id);

        // Pending expense: -300
        var pendingExp = await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Aluguel",
            Amount = 300m,
            CategoryId = expCat.Id,
            TransactionDate = today,
            IsRecurring = false,
            Status = TransactionStatus.Pending
        }, user.Id);

        Assert.NotNull(inc);
        Assert.NotNull(pendingExp);
        Assert.False(string.IsNullOrWhiteSpace(inc.WalletId));

        var summaryBefore = await txService.GetBalanceSummaryAsync(user.Id);
        Assert.Equal(1000m, summaryBefore.RealBalance);
        Assert.Equal(300m, summaryBefore.PendingExpense);
        Assert.Equal(700m, summaryBefore.ProjectedBalance);

        // Settle pending expense
        var settled = await txService.SettleTransactionAsync(pendingExp.Id, user.Id);
        Assert.NotNull(settled);
        Assert.Equal(TransactionStatus.Settled, settled!.Status);

        var summaryAfter = await txService.GetBalanceSummaryAsync(user.Id);
        Assert.Equal(700m, summaryAfter.RealBalance);
        Assert.Equal(700m, summaryAfter.ProjectedBalance);
        Assert.Equal(0m, summaryAfter.PendingExpense);
    }

    [Fact]
    public async Task Refund_ShouldRequireOriginalExpense_EnforceCap_AndDeductFromMonthlyExpense()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _) = await SeedBaseAsync(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo);

        var today = DateTime.UtcNow.Date;
        var expense = await txService.CreateTransactionAsync(new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Compra Mercado",
            Amount = 200m,
            CategoryId = expCat.Id,
            TransactionDate = today,
            IsRecurring = false
        }, user.Id);

        // Partial refund of 80 -> succeeds
        var refund1 = await txService.CreateRefundAsync(new CreateRefundRequest
        {
            RelatedTransactionId = expense.Id,
            Amount = 80m,
            RefundDate = today
        }, user.Id);

        Assert.NotNull(refund1);
        Assert.Equal(TransactionNature.Refund, refund1!.Nature);
        Assert.Equal(expCat.Id, refund1.CategoriaId);

        // Monthly report: expense should be 200 - 80 = 120, income = 0
        var monthly = (await txService.GetValuesByMonth(user.Id, today.AddDays(-1), today.AddDays(1))).ToList();
        Assert.Single(monthly);
        Assert.Equal(0m, monthly[0].Receita);
        Assert.Equal(120m, monthly[0].Despesa);

        // Exceeding remaining refundable amount (120) -> fails
        var refund2 = await txService.CreateRefundAsync(new CreateRefundRequest
        {
            RelatedTransactionId = expense.Id,
            Amount = 150m,
            RefundDate = today
        }, user.Id);

        Assert.Null(refund2);
        Assert.True(notificador.TemNotificacao());
    }

    [Fact]
    public async Task IdempotencyKey_ShouldReturnExistingTransactionWithoutDuplicating()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _) = await SeedBaseAsync(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo);

        var req = new TransactionRequest
        {
            Type = TransacaoType.Despesa,
            Description = "Café",
            Amount = 15m,
            CategoryId = expCat.Id,
            TransactionDate = DateTime.UtcNow.Date,
            IsRecurring = false
        };

        var first = await txService.CreateTransactionAsync(req, user.Id, "idem-123");
        var second = await txService.CreateTransactionAsync(req, user.Id, "idem-123");

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, await context.Transactions.CountAsync());
    }

    [Fact]
    public async Task RecurrenceService_ShouldBeIdempotent_TrackAmountHistory_AndProjectFuture()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _) = await SeedBaseAsync(context);
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var ruleRepo = new RecurrenceRuleRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);
        var service = new RecurrenceService(ruleRepo, txRepo, catRepo, walletRepo, uow, notificador);

        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var created = await service.CreateAsync(new CreateRecurrenceRuleRequest
        {
            Type = TransacaoType.Despesa,
            Title = "Netflix",
            Amount = 39.90m,
            Frequency = RecurrenceFrequency.Monthly,
            DayRule = RecurrenceDayRule.FixedDay,
            BillingDay = 10,
            AutoSettle = false,
            CategoryId = expCat.Id,
            StartDate = monthStart
        }, user.Id);

        Assert.NotNull(created);
        // Current month materialized immediately as Pending
        Assert.Equal(1, await context.Transactions.CountAsync());
        var generatedTx = await context.Transactions.SingleAsync();
        Assert.Equal(TransactionStatus.Pending, generatedTx.Status);
        Assert.Equal(EntryOrigin.Recurrence, generatedTx.Origin);

        // Running worker again in the same month must NOT duplicate
        var extraCreated = await service.GenerateDueTransactionsAsync(now);
        Assert.Equal(0, extraCreated);
        Assert.Equal(1, await context.Transactions.CountAsync());

        // Price increase preserves past transaction and records history
        var updated = await service.UpdateAmountAsync(created!.Id, new UpdateRecurrenceAmountRequest { NewAmount = 44.90m }, user.Id);
        Assert.NotNull(updated);
        Assert.Equal(44.90m, updated!.CurrentAmount);
        Assert.Single(updated.AmountHistory);
        Assert.Equal(39.90m, updated.AmountHistory[0].PreviousAmount);

        // Future 3-month projection uses new amount
        var projection = await service.GetProjectionAsync(user.Id, monthStart.AddMonths(1), monthStart.AddMonths(3).AddDays(25));
        Assert.Equal(3, projection.Count);
        Assert.All(projection, p => Assert.Equal(44.90m, p.Amount));
    }

    [Fact]
    public async Task InstallmentService_ShouldCreateExactCentsAndDeleteAtomically()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _) = await SeedBaseAsync(context);
        var planRepo = new InstallmentPlanRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var walletRepo = new WalletRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);
        var service = new InstallmentService(planRepo, txRepo, catRepo, walletRepo, tagRepo, uow, notificador);

        var plan = await service.CreateAsync(new CreateInstallmentPlanRequest
        {
            Description = "Notebook",
            TotalAmount = 100.00m,
            TotalInstallments = 3,
            CategoryId = expCat.Id,
            StartDate = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            FirstInstallmentStatus = TransactionStatus.Settled
        }, user.Id);

        Assert.NotNull(plan);
        Assert.Equal(1, plan!.SettledInstallments);

        var txs = await context.Transactions.OrderBy(t => t.ParcelaAtual).ToListAsync();
        Assert.Equal(3, txs.Count);
        Assert.Equal(33.34m, txs[0].Valor);
        Assert.Equal(33.33m, txs[1].Valor);
        Assert.Equal(33.33m, txs[2].Valor);
        Assert.Equal(TransactionStatus.Settled, txs[0].Status);
        Assert.Equal(TransactionStatus.Pending, txs[1].Status);

        var deleted = await service.DeleteAsync(plan.Id, user.Id);
        Assert.True(deleted);
        Assert.Equal(0, await context.Transactions.CountAsync());
        Assert.Equal(0, await context.InstallmentPlans.CountAsync());
    }

    [Fact]
    public async Task TagService_ShouldNormalizeAccentsAndPreventDuplicates()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, _, _) = await SeedBaseAsync(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var service = new TagService(tagRepo, notificador);

        var created = await service.CreateAsync(new CreateTagRequest { Name = "Viágem 2026" }, user.Id);
        Assert.NotNull(created);

        // Case & accent insensitive duplicate must be rejected
        var dup = await service.CreateAsync(new CreateTagRequest { Name = "viagem 2026" }, user.Id);
        Assert.Null(dup);
        Assert.True(notificador.TemNotificacao());

        // Search without accent finds tag
        var found = await service.ListAsync(user.Id, "viagem");
        Assert.Single(found);
        Assert.Equal(created!.Id, found[0].Id);
    }

    [Fact]
    public async Task InstallmentService_ShouldFilterByStatusAndCompetence_AndAutoCompleteOnLastSettle()
    {
        var (context, conn) = CreateSqliteContext();
        await using var _ = conn;
        await using var __ = context;

        var (user, expCat, _) = await SeedBaseAsync(context);
        var planRepo = new InstallmentPlanRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var walletRepo = new WalletRepository(context);
        var tagRepo = new TagRepository(context);
        var notificador = new Notificador();
        var uow = new UnitOfWork(context, notificador);

        var instService = new InstallmentService(planRepo, txRepo, catRepo, walletRepo, tagRepo, uow, notificador);
        var txService = new TransactionService(txRepo, catRepo, uow, notificador, CreateMapper(), null, walletRepo, tagRepo, installmentPlanRepository: planRepo);

        var plan = await instService.CreateAsync(new CreateInstallmentPlanRequest
        {
            Description = "Curso Online",
            TotalAmount = 200m,
            TotalInstallments = 2,
            CategoryId = expCat.Id,
            StartDate = new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc),
            FirstInstallmentStatus = TransactionStatus.Settled
        }, user.Id);

        Assert.NotNull(plan);

        // Active filter returns the plan; completed filter returns empty
        var activeBefore = await instService.ListAsync(user.Id, status: "active");
        Assert.Single(activeBefore);
        Assert.Empty(await instService.ListAsync(user.Id, status: "completed"));

        // Settle the 2nd (last) parcel -> plan auto-completes!
        var secondParcel = await context.Transactions.SingleAsync(t => t.InstallmentPlanId == plan!.Id && t.ParcelaAtual == 2);
        await txService.SettleTransactionAsync(secondParcel.Id, user.Id);

        Assert.Empty(await instService.ListAsync(user.Id, status: "active"));
        var completed = await instService.ListAsync(user.Id, status: "completed");
        Assert.Single(completed);
        Assert.Equal(InstallmentPlanStatus.Completed, completed[0].Status);

        // Filtering by competence 2026-12 finds the completed plan and reports parcel 2
        var byCompetence = await instService.ListAsync(user.Id, status: null, competence: "2026-12");
        Assert.Single(byCompetence);
        Assert.Equal(2, byCompetence[0].CompetenceInstallmentNumber);
    }
}
