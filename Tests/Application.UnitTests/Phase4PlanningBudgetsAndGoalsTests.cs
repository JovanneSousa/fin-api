using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.Mapper;
using Fin.Application.Services;
using Fin.Application.Services.Shared;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Application.UnitTests;

public class Phase4PlanningBudgetsAndGoalsTests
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
        var cfg = new MapperConfiguration(c => c.AddProfile<CategoriaProfile>(), NullLoggerFactory.Instance);
        return cfg.CreateMapper();
    }

    private static async Task<(Usuario User, Wallet Wallet, Categoria IncomeCat, Categoria FoodCat, Categoria LeisureCat, Categoria SavingsCat, Categoria UnclassifiedCat, Categoria DefaultExpCat)>
        SeedBaseAsync(ApiDbContext context)
    {
        var icon = new Icon { Id = "icon-p4", Name = "tag", Url = "fa-tag" };
        var cor = new Cor { Id = "cor-p4", Url = "#2563eb" };
        var user = new Usuario { Id = "user-p4", Nome = "Jovane", Email = "jovane@example.com" };
        var wallet = Wallet.CreateDefault(user.Id);
        wallet.InitialBalance = 1000m;

        var incomeCat = new Categoria
        {
            Id = "cat-inc-p4",
            Name = "Salário",
            Type = TransacaoType.Renda,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        var foodCat = new Categoria
        {
            Id = "cat-food-p4",
            Name = "Alimentação",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id,
            DefaultAllocationBucket = AllocationBucket.Essential
        };

        var leisureCat = new Categoria
        {
            Id = "cat-leisure-p4",
            Name = "Lazer",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id,
            DefaultAllocationBucket = AllocationBucket.Want
        };

        var savingsCat = new Categoria
        {
            Id = "cat-sav-p4",
            Name = "Aportes",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id,
            DefaultAllocationBucket = AllocationBucket.Savings
        };

        var unclassifiedCat = new Categoria
        {
            Id = "cat-uncl-p4",
            Name = "Outros",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        var defaultExpCat = new Categoria
        {
            Id = "cat-def-p4",
            Name = "Transporte Padrão",
            Type = TransacaoType.Despesa,
            UserId = null,
            IsDefault = true,
            IconId = icon.Id,
            CorId = cor.Id
        };

        context.Icon.Add(icon);
        context.Cor.Add(cor);
        context.Usuarios.Add(user);
        context.Wallets.Add(wallet);
        context.Categories.AddRange(incomeCat, foodCat, leisureCat, savingsCat, unclassifiedCat, defaultExpCat);
        await context.SaveChangesAsync();

        return (user, wallet, incomeCat, foodCat, leisureCat, savingsCat, unclassifiedCat, defaultExpCat);
    }

    private static BudgetService CreateBudgetService(ApiDbContext context, Notificador notificador)
    {
        var budgetRepo = new CategoryBudgetRepository(context);
        var reportRepo = new ReportQueryRepository(context);
        var catRepo = new CategoriaRepository(context);
        var catValidator = new CategoryValidator(catRepo, notificador);
        var uow = new UnitOfWork(context, notificador);
        return new BudgetService(budgetRepo, reportRepo, catValidator, uow, notificador);
    }

    private static AllocationRuleService CreateAllocationRuleService(ApiDbContext context, Notificador notificador)
    {
        var ruleRepo = new AllocationRuleRepository(context);
        var reportRepo = new ReportQueryRepository(context);
        var catRepo = new CategoriaRepository(context);
        return new AllocationRuleService(ruleRepo, reportRepo, catRepo, notificador);
    }

    private static GoalService CreateGoalService(ApiDbContext context, Notificador notificador)
    {
        var goalRepo = new FinancialGoalRepository(context);
        var walletRepo = new WalletRepository(context);
        var reportRepo = new ReportQueryRepository(context);
        var uow = new UnitOfWork(context, notificador);
        return new GoalService(goalRepo, walletRepo, reportRepo, uow, notificador);
    }

    [Fact]
    public async Task Budgets_ShouldComputeAccrualSpent_EvaluateThresholds_AndRejectIncomeOrDuplicate()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, incomeCat, foodCat, leisureCat, _, unclassifiedCat, _) = await SeedBaseAsync(context);
        var card = new CreditCard
        {
            Id = "card-p4",
            UserId = user.Id,
            Name = "Cartão",
            NormalizedName = "cartao",
            CreditLimit = 5000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = wallet.Id,
            IsActive = true
        };
        var invoice = new Invoice
        {
            Id = "inv-p4",
            UserId = user.Id,
            CreditCardId = card.Id,
            Competence = "2026-08",
            ClosingDate = new DateTime(2026, 8, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc),
            TotalAmount = 400m
        };
        context.CreditCards.Add(card);
        context.Invoices.Add(invoice);

        // Alimentação: 500 PIX + 400 Cartão - 100 Estorno = 800 líquido (Transfer/InvoiceSettlement/Cancelled ignorados)
        var dt = new DateTime(2026, 8, 5, 12, 0, 0, DateTimeKind.Utc);
        context.Transactions.AddRange(
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Mercado", Valor = 500m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, InvoiceId = invoice.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Restaurante", Valor = 400m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, InvoiceId = invoice.Id, Type = TransacaoType.Renda, Nature = TransactionNature.Refund, Status = TransactionStatus.Settled, Titulo = "Estorno", Valor = 100m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.InvoiceSettlement, Status = TransactionStatus.Settled, Titulo = "Pag Fatura", Valor = 400m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Transfer, Status = TransactionStatus.Settled, Titulo = "Transf", Valor = 200m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = foodCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Cancelled, Titulo = "Cancelada", Valor = 999m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = leisureCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Show", Valor = 350m, DataMovimentacao = dt, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = unclassifiedCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Diversos", Valor = 50m, DataMovimentacao = dt, Competence = "2026-08" }
        );
        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var service = CreateBudgetService(context, notificador);

        // Deve rejeitar categoria de Renda
        var invalidIncome = await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest
        {
            CategoryId = incomeCat.Id,
            Competence = "2026-08",
            PlannedAmount = 1000m
        });
        Assert.Null(invalidIncome);
        Assert.True(notificador.TemNotificacao());

        // Criar 3 orçamentos: Warning (800/1000 = 80% com limiar 75%), Exceeded (350/300), Normal (50/200)
        notificador = new Notificador();
        service = CreateBudgetService(context, notificador);

        var bFood = await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest
        {
            CategoryId = foodCat.Id,
            Competence = "2026-08",
            PlannedAmount = 1000m,
            WarningThresholdPercent = 75m
        });
        var bLeisure = await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest
        {
            CategoryId = leisureCat.Id,
            Competence = "2026-08",
            PlannedAmount = 300m
        });
        var bOther = await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest
        {
            CategoryId = unclassifiedCat.Id,
            Competence = "2026-08",
            PlannedAmount = 200m
        });

        Assert.False(notificador.TemNotificacao());
        Assert.Equal(800m, bFood!.SpentAmount);
        Assert.Equal(BudgetStatus.Warning, bFood.Status);
        Assert.Equal(BudgetStatus.Exceeded, bLeisure!.Status);
        Assert.Equal(BudgetStatus.Normal, bOther!.Status);

        // Rejeitar duplicidade na mesma competência
        var dup = await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest
        {
            CategoryId = foodCat.Id,
            Competence = "2026-08",
            PlannedAmount = 1200m
        });
        Assert.Null(dup);
        Assert.True(notificador.TemNotificacao());

        // Resumo consolidado
        notificador = new Notificador();
        service = CreateBudgetService(context, notificador);
        var summary = await service.GetMonthlyBudgetsAsync(user.Id, "2026-08");
        Assert.NotNull(summary);
        Assert.Equal(1500m, summary!.TotalPlanned);
        Assert.Equal(1200m, summary.TotalSpent);
        Assert.Equal(300m, summary.TotalRemaining);
        Assert.Equal(1, summary.NormalCount);
        Assert.Equal(1, summary.WarningCount);
        Assert.Equal(1, summary.ExceededCount);
    }

    [Fact]
    public async Task CopyPreviousBudgets_ShouldRespectOverwriteFlag()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, _, foodCat, leisureCat, _, _, _) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateBudgetService(context, notificador);

        await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest { CategoryId = foodCat.Id, Competence = "2026-07", PlannedAmount = 1000m, WarningThresholdPercent = 80m });
        await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest { CategoryId = leisureCat.Id, Competence = "2026-07", PlannedAmount = 400m, WarningThresholdPercent = 85m });
        await service.CreateBudgetAsync(user.Id, new CreateCategoryBudgetRequest { CategoryId = foodCat.Id, Competence = "2026-08", PlannedAmount = 1500m, WarningThresholdPercent = 90m });

        // Overwrite = false -> copia apenas Lazer, pula Alimentação
        var skipResult = await service.CopyFromPreviousMonthAsync(user.Id, new CopyPreviousBudgetsRequest
        {
            TargetCompetence = "2026-08",
            Overwrite = false
        });
        Assert.NotNull(skipResult);
        Assert.Equal(1, skipResult!.CopiedCount);
        Assert.Equal(0, skipResult.OverwrittenCount);
        Assert.Equal(1, skipResult.SkippedCount);
        Assert.Equal(1500m, skipResult.Items.Single(i => i.CategoryId == foodCat.Id).PlannedAmount);

        // Overwrite = true -> sobrescreve Alimentação e Lazer com valores de 2026-07
        var overwriteResult = await service.CopyFromPreviousMonthAsync(user.Id, new CopyPreviousBudgetsRequest
        {
            TargetCompetence = "2026-08",
            Overwrite = true
        });
        Assert.NotNull(overwriteResult);
        Assert.Equal(0, overwriteResult!.CopiedCount);
        Assert.Equal(2, overwriteResult.OverwrittenCount);
        Assert.Equal(0, overwriteResult.SkippedCount);
        Assert.Equal(1000m, overwriteResult.Items.Single(i => i.CategoryId == foodCat.Id).PlannedAmount);
    }

    [Fact]
    public async Task AllocationRuleAndSummary_ShouldCompute503020_Unclassified_AndTargetFallbackWithoutFakeSavings()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, incomeCat, foodCat, leisureCat, savingsCat, unclassifiedCat, _) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateAllocationRuleService(context, notificador);

        // Default virtual 50/30/20
        var defaultRule = await service.GetAllocationRuleAsync(user.Id);
        Assert.NotNull(defaultRule);
        Assert.False(defaultRule!.IsCustomized);
        Assert.Equal(50m, defaultRule.EssentialPercent);

        // Rejeitar soma != 100
        var badRule = await service.UpsertAllocationRuleAsync(user.Id, new UpsertAllocationRuleRequest
        {
            EssentialPercent = 50m,
            WantPercent = 40m,
            SavingsPercent = 20m
        });
        Assert.Null(badRule);
        Assert.True(notificador.TemNotificacao());

        // Salvar regra customizada 60/20/20 com MonthlyIncomeTarget = 5000
        notificador = new Notificador();
        service = CreateAllocationRuleService(context, notificador);
        var savedRule = await service.UpsertAllocationRuleAsync(user.Id, new UpsertAllocationRuleRequest
        {
            EssentialPercent = 60m,
            WantPercent = 20m,
            SavingsPercent = 20m,
            MonthlyIncomeTarget = 5000m
        });
        Assert.NotNull(savedRule);
        Assert.True(savedRule!.IsCustomized);

        // Cenário 1: mês sem renda lançada -> usa MonthlyIncomeTarget como IncomeBase, mas não inventa poupança fictícia
        var dtAug = new DateTime(2026, 8, 2, 12, 0, 0, DateTimeKind.Utc);
        context.Transactions.Add(new Transacao
        {
            UserId = user.Id,
            CategoriaId = foodCat.Id,
            WalletId = wallet.Id,
            Type = TransacaoType.Despesa,
            Nature = TransactionNature.Expense,
            Status = TransactionStatus.Settled,
            Titulo = "Aluguel",
            Valor = 1500m,
            DataMovimentacao = dtAug,
            Competence = "2026-08"
        });
        await context.SaveChangesAsync();

        var summaryNoIncome = await service.GetAllocationSummaryAsync(user.Id, "2026-08");
        Assert.NotNull(summaryNoIncome);
        Assert.Equal("Target", summaryNoIncome!.IncomeBaseSource);
        Assert.Equal(5000m, summaryNoIncome.IncomeBase);
        Assert.Equal(3000m, summaryNoIncome.Buckets.Single(b => b.Bucket == AllocationBucket.Essential).PlannedAmount);
        Assert.Equal(0m, summaryNoIncome.Buckets.Single(b => b.Bucket == AllocationBucket.Savings).RealizedAmount);

        // Cenário 2: lança renda 10000 + Lazer 1500 + Aportes (Savings) 1000 + Outros (Unclassified) 500
        // TotalExpense = 1500 + 1500 + 1000 + 500 = 4500; Residual = 5500; SavingsRealized = 1000 + 5500 = 6500
        context.Transactions.AddRange(
            new Transacao { UserId = user.Id, CategoriaId = incomeCat.Id, WalletId = wallet.Id, Type = TransacaoType.Renda, Nature = TransactionNature.Income, Status = TransactionStatus.Settled, Titulo = "Salário", Valor = 10000m, DataMovimentacao = dtAug, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = leisureCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Viagem", Valor = 1500m, DataMovimentacao = dtAug, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = savingsCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Tesouro", Valor = 1000m, DataMovimentacao = dtAug, Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = unclassifiedCat.Id, WalletId = wallet.Id, Type = TransacaoType.Despesa, Nature = TransactionNature.Expense, Status = TransactionStatus.Settled, Titulo = "Taxa", Valor = 500m, DataMovimentacao = dtAug, Competence = "2026-08" }
        );
        await context.SaveChangesAsync();

        var summaryActual = await service.GetAllocationSummaryAsync(user.Id, "2026-08");
        Assert.NotNull(summaryActual);
        Assert.Equal("Actual", summaryActual!.IncomeBaseSource);
        Assert.Equal(10000m, summaryActual.IncomeBase);
        Assert.Equal(1500m, summaryActual.Buckets.Single(b => b.Bucket == AllocationBucket.Essential).RealizedAmount);
        Assert.Equal(1500m, summaryActual.Buckets.Single(b => b.Bucket == AllocationBucket.Want).RealizedAmount);
        Assert.Equal(6500m, summaryActual.Buckets.Single(b => b.Bucket == AllocationBucket.Savings).RealizedAmount);
        Assert.Equal("OnTarget", summaryActual.Buckets.Single(b => b.Bucket == AllocationBucket.Savings).Status);
        Assert.Equal(500m, summaryActual.UnclassifiedAmount);
        Assert.Single(summaryActual.UnclassifiedCategories);
    }

    [Fact]
    public async Task CategoryAllocationOverride_ShouldIsolatePerUserOnDefaultCategory_AndBlockIncomeCategory()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user1, _, incomeCat, _, _, _, _, defaultExpCat) = await SeedBaseAsync(context);
        var user2 = new Usuario { Id = "user-p4-b", Nome = "Maria", Email = "maria@example.com" };
        context.Usuarios.Add(user2);
        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var catRepo = new CategoriaRepository(context);
        var txRepo = new TransacaoRepository(context);
        var uow = new UnitOfWork(context, notificador);
        var catService = new CategoriaService(catRepo, txRepo, uow, notificador, CreateMapper());

        // Usuário 1 define Essential na categoria padrão
        var updatedU1 = await catService.AtualizarCategoria(
            new CategoriaUpdateDTO { AllocationBucket = AllocationBucket.Essential },
            user1.Id,
            defaultExpCat.Id);

        Assert.False(notificador.TemNotificacao());
        Assert.Equal(AllocationBucket.Essential, updatedU1.AllocationBucket);

        // Usuário 2 continua vendo null (sem vazamento entre usuários)
        var viewedByU2 = await catService.ObterCategoriaId(defaultExpCat.Id, user2.Id);
        Assert.Null(viewedByU2.AllocationBucket);

        // Usuário 1 limpa o balde
        var clearedU1 = await catService.AtualizarCategoria(
            new CategoriaUpdateDTO { ClearAllocationBucket = true },
            user1.Id,
            defaultExpCat.Id);
        Assert.Null(clearedU1.AllocationBucket);

        // Categoria padrão com DefaultAllocationBucket pré-definido (ex.: Casa -> Essential):
        // override para Want não afeta user2, e voltar para Essential remove override redundante
        defaultExpCat.DefaultAllocationBucket = AllocationBucket.Essential;
        await context.SaveChangesAsync();

        var overrideWantU1 = await catService.AtualizarCategoria(
            new CategoriaUpdateDTO { AllocationBucket = AllocationBucket.Want },
            user1.Id,
            defaultExpCat.Id);
        Assert.Equal(AllocationBucket.Want, overrideWantU1.AllocationBucket);
        Assert.Equal(AllocationBucket.Essential, (await catService.ObterCategoriaId(defaultExpCat.Id, user2.Id)).AllocationBucket);

        var backToDefaultU1 = await catService.AtualizarCategoria(
            new CategoriaUpdateDTO { AllocationBucket = AllocationBucket.Essential },
            user1.Id,
            defaultExpCat.Id);
        Assert.Equal(AllocationBucket.Essential, backToDefaultU1.AllocationBucket);
        Assert.Empty(context.UserCategoryAllocations.Where(a => a.UserId == user1.Id && a.CategoryId == defaultExpCat.Id).ToList());

        // Bloqueia balde em categoria de Renda
        var invalidIncome = await catService.AtualizarCategoria(
            new CategoriaUpdateDTO { AllocationBucket = AllocationBucket.Savings },
            user1.Id,
            incomeCat.Id);
        Assert.Null(invalidIncome);
        Assert.True(notificador.TemNotificacao());
    }

    [Fact]
    public async Task ManualGoal_ShouldHandleContributions_Withdrawals_Completion_AndDeletion()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, _, _, _, _, _, _) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateGoalService(context, notificador);

        var created = await service.CreateAsync(user.Id, new CreateFinancialGoalRequest
        {
            Name = "Viagem Japão",
            Nickname = "Japão",
            TargetAmount = 10000m,
            InitialAmount = 2000m,
            StartDate = DateTime.UtcNow.AddDays(-30),
            TargetDate = DateTime.UtcNow.AddDays(300),
            LinkType = GoalLinkType.Manual
        });

        Assert.NotNull(created);
        Assert.Equal(2000m, created!.CurrentAmount);
        Assert.Equal(20m, created.ProgressPercent);
        Assert.Single(created.Contributions!);

        // Aporte de 8000 -> conclui a meta
        var afterDeposit = await service.AddContributionAsync(user.Id, created.Id, new GoalContributionRequest
        {
            Amount = 8000m,
            Notes = "Bônus anual"
        });
        Assert.NotNull(afterDeposit);
        Assert.Equal(10000m, afterDeposit!.CurrentAmount);
        Assert.Equal(GoalStatus.Completed, afterDeposit.Status);
        Assert.Equal(GoalPaceStatus.Completed, afterDeposit.PaceStatus);
        Assert.Equal(0m, afterDeposit.SuggestedMonthlyContribution);

        // Resgate de 1000 -> volta para Active
        var afterWithdraw = await service.WithdrawContributionAsync(user.Id, created.Id, new GoalContributionRequest
        {
            Amount = 1000m,
            Notes = "Ajuste"
        });
        Assert.NotNull(afterWithdraw);
        Assert.Equal(9000m, afterWithdraw!.CurrentAmount);
        Assert.Equal(GoalStatus.Active, afterWithdraw.Status);

        // Excluir contribuição de resgate -> volta para 10000 e Completed
        var withdrawId = afterWithdraw.Contributions!.First(c => c.Type == GoalContributionType.Withdrawal).Id;
        var afterDeleteContrib = await service.DeleteContributionAsync(user.Id, created.Id, withdrawId);
        Assert.NotNull(afterDeleteContrib);
        Assert.Equal(10000m, afterDeleteContrib!.CurrentAmount);
        Assert.Equal(GoalStatus.Completed, afterDeleteContrib.Status);

        // Resolução AI-Ready case/accent-insensitive
        var resolved = await service.ResolveAsync(user.Id, "japao");
        Assert.Single(resolved);
        Assert.Equal(created.Id, resolved[0].Id);
    }

    [Fact]
    public async Task LinkedGoals_ShouldComputeRealtimeBalanceFromWalletAndReserve_AndBlockManualContributions()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, wallet, incomeCat, _, _, _, _, _) = await SeedBaseAsync(context);
        // Wallet InitialBalance = 1000 + Settled Income 2500 = 3500 (Pending 500 ignorado)
        context.Transactions.AddRange(
            new Transacao { UserId = user.Id, CategoriaId = incomeCat.Id, WalletId = wallet.Id, Type = TransacaoType.Renda, Nature = TransactionNature.Income, Status = TransactionStatus.Settled, Titulo = "Freela", Valor = 2500m, DataMovimentacao = DateTime.UtcNow.AddDays(-2), Competence = "2026-08" },
            new Transacao { UserId = user.Id, CategoriaId = incomeCat.Id, WalletId = wallet.Id, Type = TransacaoType.Renda, Nature = TransactionNature.Income, Status = TransactionStatus.Pending, Titulo = "Pendente", Valor = 500m, DataMovimentacao = DateTime.UtcNow.AddDays(-1), Competence = "2026-08" }
        );
        var reserve = new WalletReserve
        {
            Id = "res-p4",
            UserId = user.Id,
            WalletId = wallet.Id,
            Name = "Reserva Emergência",
            NormalizedName = "reserva emergencia",
            CurrentAmount = 4200m,
            IsActive = true
        };
        context.WalletReserves.Add(reserve);
        await context.SaveChangesAsync();

        var notificador = new Notificador();
        var service = CreateGoalService(context, notificador);

        var walletGoal = await service.CreateAsync(user.Id, new CreateFinancialGoalRequest
        {
            Name = "Meta Conta",
            TargetAmount = 10000m,
            LinkType = GoalLinkType.Wallet,
            WalletId = wallet.Id
        });

        var reserveGoal = await service.CreateAsync(user.Id, new CreateFinancialGoalRequest
        {
            Name = "Meta Caixinha",
            TargetAmount = 6000m,
            LinkType = GoalLinkType.WalletReserve,
            WalletReserveId = reserve.Id
        });

        Assert.NotNull(walletGoal);
        Assert.Equal(3500m, walletGoal!.CurrentAmount);
        Assert.Equal(35m, walletGoal.ProgressPercent);
        Assert.Null(walletGoal.SuggestedMonthlyContribution); // TargetDate == null

        Assert.NotNull(reserveGoal);
        Assert.Equal(4200m, reserveGoal!.CurrentAmount);
        Assert.Equal(70m, reserveGoal.ProgressPercent);

        // Deve bloquear aporte manual em meta vinculada
        var blocked = await service.AddContributionAsync(user.Id, reserveGoal.Id, new GoalContributionRequest { Amount = 100m });
        Assert.Null(blocked);
        Assert.True(notificador.TemNotificacao());
    }

    [Fact]
    public void FinancialGoal_DomainPaceAndSuggestedMonthly_ShouldFollowLinear5ppBand()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var target = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc); // ~304 dias (~10 meses)
        var mid = start.AddDays(152); // 50% do prazo decorrido

        var goal = new FinancialGoal
        {
            TargetAmount = 10000m,
            StartDate = start,
            TargetDate = target
        };

        // 50% esperado: 60% = Ahead, 52% = OnTrack, 40% = Behind, 100% = Completed, após prazo = Overdue
        Assert.Equal(GoalPaceStatus.Ahead, goal.EvaluatePace(6000m, mid));
        Assert.Equal(GoalPaceStatus.OnTrack, goal.EvaluatePace(5200m, mid));
        Assert.Equal(GoalPaceStatus.Behind, goal.EvaluatePace(4000m, mid));
        Assert.Equal(GoalPaceStatus.Completed, goal.EvaluatePace(10000m, mid));
        Assert.Equal(GoalPaceStatus.Overdue, goal.EvaluatePace(8000m, target.AddDays(1)));

        // Aporte mensal sugerido faltando 5000 em ~5 meses -> ~1000/mês
        var suggested = goal.CalculateSuggestedMonthlyContribution(5000m, mid);
        Assert.NotNull(suggested);
        Assert.InRange(suggested!.Value, 990m, 1010m);

        // Após prazo (Overdue) -> sugere o saldo restante inteiro
        Assert.Equal(2000m, goal.CalculateSuggestedMonthlyContribution(8000m, target.AddDays(5)));
    }
}
