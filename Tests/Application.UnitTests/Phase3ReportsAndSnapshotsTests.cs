using Fin.Application.DTOs;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Application.UnitTests;

public class Phase3ReportsAndSnapshotsTests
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

    private static async Task<(Usuario User, Wallet Wallet, Categoria IncomeCat, Categoria ExpenseCat, CreditCard Card)> SeedBaseAsync(ApiDbContext context)
    {
        var icon = new Icon { Id = "icon-p3", Name = "wallet", Url = "fa-wallet" };
        var cor = new Cor { Id = "cor-p3", Url = "#15803d" };
        var user = new Usuario { Id = "user-p3", Nome = "Jovane", Email = "jovane@example.com" };

        var wallet = Wallet.CreateDefault(user.Id);
        wallet.InitialBalance = 5000m;

        var incomeCat = new Categoria
        {
            Id = "cat-inc-p3",
            Name = "Salário",
            Type = TransacaoType.Renda,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        var expenseCat = new Categoria
        {
            Id = "cat-exp-p3",
            Name = "Moradia",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        var card = new CreditCard
        {
            Id = "card-p3",
            UserId = user.Id,
            Name = "Nubank Ultravioleta",
            Nickname = "Nubank",
            NormalizedName = "nubank ultravioleta",
            CreditLimit = 10000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id,
            IsActive = true
        };

        context.Icon.Add(icon);
        context.Cor.Add(cor);
        context.Usuarios.Add(user);
        context.Wallets.Add(wallet);
        context.Categories.AddRange(incomeCat, expenseCat);
        context.CreditCards.Add(card);
        await context.SaveChangesAsync();

        return (user, wallet, incomeCat, expenseCat, card);
    }

    private static (MonthlySnapshotService Snapshots, PatrimonyReportService Patrimony, AnalyticsReportService Analytics)
        CreateServices(ApiDbContext context, Notificador notificador)
    {
        var snapRepo = new MonthlySnapshotRepository(context);
        var queryRepo = new ReportQueryRepository(context);
        var snapSvc = new MonthlySnapshotService(snapRepo, queryRepo, notificador);
        var patSvc = new PatrimonyReportService(queryRepo, snapSvc, notificador);
        var anaSvc = new AnalyticsReportService(queryRepo, notificador);
        return (snapSvc, patSvc, anaSvc);
    }

    [Fact]
    public async Task NetWorthAndSnapshots_ShouldComputeCashMinusAllUnpaidCardPassives_AndLazyBackfillHistory()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, incomeCat, expenseCat, card) = await SeedBaseAsync(context);
        var now = DateTime.UtcNow;
        var currStart = new DateTime(now.Year, now.Month, 5, 12, 0, 0, DateTimeKind.Utc);
        var nextMonth = currStart.AddMonths(1);

        // Reserve 1500 in Caixinha
        context.WalletReserves.Add(new WalletReserve
        {
            UserId = user.Id,
            WalletId = wallet.Id,
            Name = "Emergência",
            NormalizedName = "emergencia",
            CurrentAmount = 1500m,
            IsActive = true
        });

        // Two unpaid invoices: current month (800, 200 paid -> 600 remaining) + future month (400 remaining)
        context.Invoices.AddRange(
            new Invoice
            {
                Id = "inv-1",
                UserId = user.Id,
                CreditCardId = card.Id,
                Competence = Transacao.FormatCompetence(currStart),
                ClosingDate = currStart.AddDays(5),
                DueDate = currStart.AddDays(12),
                Status = InvoiceStatus.PartiallyPaid,
                TotalAmount = 800m,
                PaidAmount = 200m
            },
            new Invoice
            {
                Id = "inv-2",
                UserId = user.Id,
                CreditCardId = card.Id,
                Competence = Transacao.FormatCompetence(nextMonth),
                ClosingDate = nextMonth.AddDays(5),
                DueDate = nextMonth.AddDays(12),
                Status = InvoiceStatus.Open,
                TotalAmount = 400m,
                PaidAmount = 0m
            });

        // Current month income +1000 settled -> TotalCash = 5000 + 1000 = 6000
        context.Transactions.Add(new Transacao
        {
            UserId = user.Id,
            Titulo = "Salário",
            Valor = 1000m,
            Type = TransacaoType.Renda,
            Nature = TransactionNature.Income,
            Status = TransactionStatus.Settled,
            CategoriaId = incomeCat.Id,
            WalletId = wallet.Id,
            DataMovimentacao = currStart,
            Competence = Transacao.FormatCompetence(currStart)
        });
        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var (snapSvc, patSvc, _) = CreateServices(context, notificador);

        var netWorth = await patSvc.GetNetWorthAsync(user.Id, months: 6);
        Assert.False(notificador.TemNotificacao());
        Assert.Equal(6000m, netWorth.TotalCash);
        Assert.Equal(1500m, netWorth.ReservedCash);
        Assert.Equal(4500m, netWorth.AvailableCash);
        Assert.Equal(1000m, netWorth.CreditCardPassives); // 600 + 400 (all unpaid including future)
        Assert.Equal(5000m, netWorth.NetWorth); // 6000 - 1000
        Assert.Equal(6, netWorth.History.Count); // Lazy backfill generated 6 months
        Assert.Equal(6, await context.MonthlySnapshots.CountAsync());

        // Recalculate current month idempotently (no duplicate row)
        var recalculated = await snapSvc.RecalculateMonthAsync(user.Id);
        Assert.NotNull(recalculated);
        Assert.Equal(6, await context.MonthlySnapshots.CountAsync());
        Assert.Equal(5000m, recalculated!.NetWorth);
    }

    [Fact]
    public async Task CashFlowForecast_ShouldCombinePendingInvoicesAndVirtualRecurrences_WithoutDoubleCountingAndFlagNegativeRisk()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, _, expenseCat, card) = await SeedBaseAsync(context);
        wallet.InitialBalance = 1000m;

        var now = DateTime.UtcNow;
        var currMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var currComp = Transacao.FormatCompetence(currMonth);

        // Active monthly recurrence of 700 (already materialized in current month, virtual in months +1 and +2)
        var rule = new RecurrenceRule
        {
            Id = "rec-aluguel",
            UserId = user.Id,
            Title = "Aluguel",
            Type = TransacaoType.Despesa,
            CurrentAmount = 700m,
            CategoryId = expenseCat.Id,
            WalletId = wallet.Id,
            Frequency = RecurrenceFrequency.Monthly,
            DayRule = RecurrenceDayRule.FixedDay,
            BillingDay = 10,
            StartDate = currMonth.AddMonths(-1),
            Status = RecurrenceStatus.Active
        };
        context.RecurrenceRules.Add(rule);

        // Materialized pending tx for current month (must NOT be double-counted with virtual recurrence)
        context.Transactions.Add(new Transacao
        {
            UserId = user.Id,
            Titulo = "Aluguel",
            Valor = 700m,
            Type = TransacaoType.Despesa,
            Nature = TransactionNature.Expense,
            Status = TransactionStatus.Pending,
            CategoriaId = expenseCat.Id,
            WalletId = wallet.Id,
            RecurrenceRuleId = rule.Id,
            DataMovimentacao = currMonth.AddDays(9),
            Competence = currComp
        });

        // Unpaid invoice of 500 due in current month -> current month outflows = 700 + 500 = 1200 -> closing = 1000 - 1200 = -200
        context.Invoices.Add(new Invoice
        {
            Id = "inv-due-curr",
            UserId = user.Id,
            CreditCardId = card.Id,
            Competence = currComp,
            ClosingDate = currMonth.AddDays(5),
            DueDate = currMonth.AddDays(14),
            Status = InvoiceStatus.Open,
            TotalAmount = 500m,
            PaidAmount = 0m
        });

        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var (_, patSvc, _) = CreateServices(context, notificador);

        var forecast = await patSvc.GetCashFlowForecastAsync(user.Id, months: 3);
        Assert.Equal(3, forecast.Months.Count);
        Assert.Equal(1000m, forecast.OpeningBalance);

        // Month 0: 700 scheduled (not 1400!), 0 virtual recurring, 500 invoice -> closing -200
        var m0 = forecast.Months[0];
        Assert.Equal(700m, m0.ScheduledExpense);
        Assert.Equal(0m, m0.ProjectedRecurringExpense);
        Assert.Equal(500m, m0.InvoicesDue);
        Assert.Equal(-200m, m0.ClosingBalance);
        Assert.True(m0.IsNegativeRisk);

        // Month 1: virtual recurring 700 -> closing -900
        var m1 = forecast.Months[1];
        Assert.Equal(700m, m1.ProjectedRecurringExpense);
        Assert.Equal(-900m, m1.ClosingBalance);

        Assert.True(forecast.HasNegativeBalanceRisk);
        Assert.Equal(currComp, forecast.FirstNegativeMonth);
    }

    [Fact]
    public async Task FinancialHealthAndComparative_ShouldClassifyFixedVsVariable_AndRespectAccrualVsCashRegimes()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, incomeCat, expenseCat, card) = await SeedBaseAsync(context);
        var monthStart = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var comp = "2026-11";

        var plan = new InstallmentPlan
        {
            Id = "plan-1",
            UserId = user.Id,
            OriginalDescription = "Notebook",
            TotalAmount = 2000m,
            TotalInstallments = 2,
            StartDate = monthStart,
            CategoryId = expenseCat.Id,
            CreditCardId = card.Id,
            Status = InstallmentPlanStatus.Active
        };
        var inv = new Invoice
        {
            Id = "inv-nov",
            UserId = user.Id,
            CreditCardId = card.Id,
            Competence = comp,
            ClosingDate = monthStart.AddDays(9),
            DueDate = monthStart.AddDays(16),
            Status = InvoiceStatus.Paid,
            TotalAmount = 1000m,
            PaidAmount = 1000m
        };
        context.InstallmentPlans.Add(plan);
        context.Invoices.Add(inv);

        // Income 5000 (wallet)
        // Fixed expense: 1000 (credit card installment)
        // Variable expense: 500 (wallet)
        // Invoice settlement: 1000 (wallet, Cash regime only!)
        context.Transactions.AddRange(
            new Transacao
            {
                UserId = user.Id,
                Titulo = "Salário Nov",
                Valor = 5000m,
                Type = TransacaoType.Renda,
                Nature = TransactionNature.Income,
                Status = TransactionStatus.Settled,
                CategoriaId = incomeCat.Id,
                WalletId = wallet.Id,
                DataMovimentacao = monthStart.AddDays(2),
                Competence = comp
            },
            new Transacao
            {
                UserId = user.Id,
                Titulo = "Notebook (1/2)",
                Valor = 1000m,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.Expense,
                Status = TransactionStatus.Settled,
                CategoriaId = expenseCat.Id,
                InvoiceId = inv.Id,
                InstallmentPlanId = plan.Id,
                DataMovimentacao = monthStart.AddDays(4),
                Competence = comp
            },
            new Transacao
            {
                UserId = user.Id,
                Titulo = "Mercado",
                Valor = 500m,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.Expense,
                Status = TransactionStatus.Settled,
                CategoriaId = expenseCat.Id,
                WalletId = wallet.Id,
                DataMovimentacao = monthStart.AddDays(6),
                Competence = comp
            },
            new Transacao
            {
                UserId = user.Id,
                Titulo = "Pagamento Fatura Nubank",
                Valor = 1000m,
                Type = TransacaoType.Despesa,
                Nature = TransactionNature.InvoiceSettlement,
                Status = TransactionStatus.Settled,
                CategoriaId = expenseCat.Id,
                WalletId = wallet.Id,
                DataMovimentacao = monthStart.AddDays(16),
                Competence = comp
            });
        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var (_, _, anaSvc) = CreateServices(context, notificador);

        // Financial Health (Accrual): Income 5000, Fixed 1000, Variable 500 -> TotalExpense 1500 (no double count with settlement!)
        var health = await anaSvc.GetFinancialHealthAsync(user.Id, comp);
        Assert.NotNull(health);
        Assert.Equal(5000m, health!.TotalIncome);
        Assert.Equal(1500m, health.TotalExpense);
        Assert.Equal(1000m, health.FixedExpenses);
        Assert.Equal(500m, health.VariableExpenses);
        Assert.Equal(3500m, health.SavingsAmount);
        Assert.Equal(70m, health.SavingsRate);
        Assert.Equal(20m, health.CommittedIncomeRatio);
        Assert.Equal("Healthy", health.HealthStatus);

        // Comparative Accrual: excludes InvoiceSettlement -> 1500
        var accrual = await anaSvc.GetComparativeAsync(user.Id, new ComparativeReportFilter
        {
            StartDate = monthStart,
            EndDate = monthStart.AddMonths(1).AddDays(-1),
            Regime = AccountingRegime.Accrual
        });
        Assert.NotNull(accrual);
        Assert.Equal(1500m, accrual!.TotalExpense);

        // Comparative Cash: excludes card purchase (InvoiceId != null), includes InvoiceSettlement -> 500 + 1000 = 1500
        var cash = await anaSvc.GetComparativeAsync(user.Id, new ComparativeReportFilter
        {
            StartDate = monthStart,
            EndDate = monthStart.AddMonths(1).AddDays(-1),
            Regime = AccountingRegime.Cash
        });
        Assert.NotNull(cash);
        Assert.Equal(1500m, cash!.TotalExpense);
        Assert.NotEmpty(cash.CategoryDre);
    }

    [Fact]
    public async Task CalendarReport_ShouldConsolidatePendingTransactionsInvoicesAndVirtualRecurrences()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, _, expenseCat, card) = await SeedBaseAsync(context);
        var monthStart = new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        context.Transactions.Add(new Transacao
        {
            UserId = user.Id,
            Titulo = "Conta de Luz",
            Valor = 180m,
            Type = TransacaoType.Despesa,
            Nature = TransactionNature.Expense,
            Status = TransactionStatus.Pending,
            CategoriaId = expenseCat.Id,
            WalletId = wallet.Id,
            DataMovimentacao = new DateTime(2027, 2, 10, 12, 0, 0, DateTimeKind.Utc),
            Competence = "2027-02"
        });

        context.Invoices.Add(new Invoice
        {
            Id = "inv-feb",
            UserId = user.Id,
            CreditCardId = card.Id,
            Competence = "2027-02",
            ClosingDate = new DateTime(2027, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2027, 2, 17, 0, 0, 0, DateTimeKind.Utc),
            Status = InvoiceStatus.Open,
            TotalAmount = 950m,
            PaidAmount = 0m
        });

        context.RecurrenceRules.Add(new RecurrenceRule
        {
            Id = "rec-internet",
            UserId = user.Id,
            Title = "Internet Fibra",
            Type = TransacaoType.Despesa,
            CurrentAmount = 120m,
            CategoryId = expenseCat.Id,
            WalletId = wallet.Id,
            Frequency = RecurrenceFrequency.Monthly,
            DayRule = RecurrenceDayRule.FixedDay,
            BillingDay = 10,
            StartDate = monthStart.AddMonths(-2),
            Status = RecurrenceStatus.Active
        });

        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var (_, _, anaSvc) = CreateServices(context, notificador);

        var calendar = await anaSvc.GetCalendarAsync(user.Id, 2027, 2);
        Assert.NotNull(calendar);
        Assert.Equal("2027-02", calendar!.Competence);
        Assert.Equal(1250m, calendar.TotalOutflows); // 180 + 120 + 950
        Assert.Equal(2, calendar.Days.Count); // Day 10 and Day 17
        Assert.Equal(2, calendar.Days.First(d => d.Day == 10).Events.Count);
        Assert.Single(calendar.Days.First(d => d.Day == 17).Events);
    }
}
