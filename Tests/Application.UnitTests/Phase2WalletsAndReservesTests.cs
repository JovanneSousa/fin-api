using Fin.Application.DTOs;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Application.UnitTests;

public class Phase2WalletsAndReservesTests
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

    private static async Task<(Usuario User, Categoria ExpenseCat, Wallet DefaultWallet)> SeedBaseAsync(ApiDbContext context)
    {
        var icon = new Icon { Id = "icon-1", Name = "wallet", Url = "fa-wallet" };
        var cor = new Cor { Id = "cor-1", Url = "#15803d" };
        var user = new Usuario { Id = "user-1", Nome = "Jovane", Email = "jovane@example.com" };
        var wallet = Wallet.CreateDefault(user.Id);
        wallet.InitialBalance = 1000m;

        var expenseCat = new Categoria
        {
            Id = "cat-exp",
            Name = "Geral",
            Type = TransacaoType.Despesa,
            UserId = user.Id,
            IconId = icon.Id,
            CorId = cor.Id
        };

        context.Icon.Add(icon);
        context.Cor.Add(cor);
        context.Usuarios.Add(user);
        context.Wallets.Add(wallet);
        context.Categories.Add(expenseCat);
        await context.SaveChangesAsync();
        return (user, expenseCat, wallet);
    }

    private static WalletService CreateService(ApiDbContext context, Notificador notificador)
    {
        var walletRepo = new WalletRepository(context);
        var txRepo = new TransacaoRepository(context);
        var catRepo = new CategoriaRepository(context);
        var uow = new UnitOfWork(context, notificador, NullLogger<UnitOfWork>.Instance);
        return new WalletService(walletRepo, txRepo, notificador, catRepo, uow);
    }

    [Fact]
    public async Task CreateUpdateAndSetDefaultWallet_ShouldSwitchDefaultAtomically()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, defaultWallet) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateService(context, notificador);

        var created = await service.CreateAsync(new CreateWalletRequest
        {
            Name = "Nubank Conta",
            Nickname = "Nubank",
            Type = WalletType.Payment,
            InitialBalance = 500m
        }, user.Id);

        Assert.NotNull(created);
        Assert.False(notificador.TemNotificacao());
        Assert.False(created!.IsDefault);
        Assert.Equal(500m, created.RealBalance);
        Assert.Equal(500m, created.AvailableBalance);

        var updated = await service.UpdateAsync(created.Id, new UpdateWalletRequest
        {
            Name = "NuConta",
            Nickname = "Nu",
            Type = WalletType.Checking
        }, user.Id);

        Assert.NotNull(updated);
        Assert.Equal("NuConta", updated!.Name);
        Assert.Equal("Nu", updated.Nickname);

        var newDefault = await service.SetDefaultAsync(created.Id, user.Id);
        Assert.NotNull(newDefault);
        Assert.True(newDefault!.IsDefault);

        var oldDefault = await service.GetByIdAsync(defaultWallet.Id, user.Id);
        Assert.NotNull(oldDefault);
        Assert.False(oldDefault!.IsDefault);
    }

    [Fact]
    public async Task TransferBetweenWallets_ShouldUpdateIndividualBalances_AndKeepConsolidatedNeutralAndExcludeFromMonthlyChart()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, defaultWallet) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateService(context, notificador);
        var txRepo = new TransacaoRepository(context);

        var nubank = await service.CreateAsync(new CreateWalletRequest
        {
            Name = "Nubank",
            Type = WalletType.Checking,
            InitialBalance = 200m
        }, user.Id);
        Assert.NotNull(nubank);

        var now = DateTime.UtcNow;
        var nextMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        var beforeConsolidated = await txRepo.GetBalanceSummaryAsync(user.Id, nextMonth);
        Assert.Equal(1200m, beforeConsolidated.RealBalance);

        var transfer = await service.TransferAsync(new TransferBetweenWalletsRequest
        {
            SourceWalletId = defaultWallet.Id,
            DestinationWalletId = nubank!.Id,
            Amount = 350m,
            Description = "Reserva mensal"
        }, user.Id);

        Assert.NotNull(transfer);
        Assert.False(notificador.TemNotificacao());
        Assert.Equal(650m, transfer!.SourceWallet.RealBalance);
        Assert.Equal(550m, transfer.DestinationWallet.RealBalance);

        var afterConsolidated = await txRepo.GetBalanceSummaryAsync(user.Id, nextMonth);
        Assert.Equal(1200m, afterConsolidated.RealBalance);

        var monthly = await txRepo.GetValuesByMonth(user.Id, now.AddMonths(-1), now.AddMonths(1));
        Assert.Empty(monthly);
    }

    [Fact]
    public async Task AdjustBalance_ShouldCreateBalanceAdjustment_AndStayExcludedFromMonthlyExpenses()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, defaultWallet) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateService(context, notificador);
        var txRepo = new TransacaoRepository(context);

        var adjust = await service.AdjustBalanceAsync(defaultWallet.Id, new AdjustWalletBalanceRequest
        {
            TargetRealBalance = 1250m,
            Reason = "Extrato bancário"
        }, user.Id);

        Assert.NotNull(adjust);
        Assert.False(notificador.TemNotificacao());
        Assert.Equal(250m, adjust!.Delta);
        Assert.Equal(1250m, adjust.Wallet.RealBalance);
        Assert.NotNull(adjust.AdjustmentTransactionId);

        var now = DateTime.UtcNow;
        var monthly = await txRepo.GetValuesByMonth(user.Id, now.AddMonths(-1), now.AddMonths(1));
        Assert.Empty(monthly);
    }

    [Fact]
    public async Task WalletReserves_ShouldEnforceAvailableBalance_AndCalculateProgress()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, defaultWallet) = await SeedBaseAsync(context);
        var notificador = new Notificador();
        var service = CreateService(context, notificador);

        var reserve = await service.CreateReserveAsync(defaultWallet.Id, new CreateWalletReserveRequest
        {
            Name = "Reserva de Emergência",
            TargetAmount = 2000m,
            InitialAmount = 400m
        }, user.Id);

        Assert.NotNull(reserve);
        Assert.Equal(400m, reserve!.CurrentAmount);
        Assert.Equal(20m, reserve.ProgressPercentage);

        var walletAfterCreate = await service.GetByIdAsync(defaultWallet.Id, user.Id);
        Assert.Equal(1000m, walletAfterCreate!.RealBalance);
        Assert.Equal(400m, walletAfterCreate.ReservedBalance);
        Assert.Equal(600m, walletAfterCreate.AvailableBalance);

        // Attempting to allocate above AvailableBalance (600) must fail
        var failedAllocate = await service.AllocateReserveAsync(defaultWallet.Id, reserve.Id, new WalletReserveMovementRequest { Amount = 650m }, user.Id);
        Assert.Null(failedAllocate);
        Assert.True(notificador.TemNotificacao());

        var cleanNotificador = new Notificador();
        var cleanService = CreateService(context, cleanNotificador);

        var allocated = await cleanService.AllocateReserveAsync(defaultWallet.Id, reserve.Id, new WalletReserveMovementRequest { Amount = 600m }, user.Id);
        Assert.NotNull(allocated);
        Assert.Equal(1000m, allocated!.CurrentAmount);
        Assert.Equal(50m, allocated.ProgressPercentage);

        // Cannot delete reserve with balance > 0
        var deleteWithBalance = await cleanService.DeleteReserveAsync(defaultWallet.Id, reserve.Id, user.Id);
        Assert.False(deleteWithBalance);
        Assert.True(cleanNotificador.TemNotificacao());

        var redeemNotificador = new Notificador();
        var redeemService = CreateService(context, redeemNotificador);
        var redeemed = await redeemService.RedeemReserveAsync(defaultWallet.Id, reserve.Id, new WalletReserveMovementRequest { Amount = 1000m }, user.Id);
        Assert.NotNull(redeemed);
        Assert.Equal(0m, redeemed!.CurrentAmount);

        var deleted = await redeemService.DeleteReserveAsync(defaultWallet.Id, reserve.Id, user.Id);
        Assert.True(deleted);
        Assert.False(redeemNotificador.TemNotificacao());
    }

    [Fact]
    public async Task ArchiveWallet_ShouldBlockDefaultNonZeroReserveAndActiveCard_ThenAllowWhenClean()
    {
        var (context, connection) = CreateSqliteContext();
        await using var _ = connection;
        await using var __ = context;

        var (user, _, defaultWallet) = await SeedBaseAsync(context);

        // 1. Default wallet cannot be archived
        var n1 = new Notificador();
        var s1 = CreateService(context, n1);
        Assert.False(await s1.ArchiveAsync(defaultWallet.Id, user.Id));
        Assert.True(n1.TemNotificacao());

        // 2. Non-default wallet with balance != 0 cannot be archived
        var n2 = new Notificador();
        var s2 = CreateService(context, n2);
        var second = await s2.CreateAsync(new CreateWalletRequest
        {
            Name = "Carteira Secundária",
            Type = WalletType.Cash,
            InitialBalance = 150m
        }, user.Id);
        Assert.NotNull(second);
        Assert.False(await s2.ArchiveAsync(second!.Id, user.Id));
        Assert.True(n2.TemNotificacao());

        // 3. Zero balance via transfer, then attach active credit card -> still blocked
        var n3 = new Notificador();
        var s3 = CreateService(context, n3);
        var transfer = await s3.TransferAsync(new TransferBetweenWalletsRequest
        {
            SourceWalletId = second.Id,
            DestinationWalletId = defaultWallet.Id,
            Amount = 150m
        }, user.Id);
        Assert.NotNull(transfer);

        context.CreditCards.Add(new CreditCard
        {
            UserId = user.Id,
            Name = "Card Test",
            NormalizedName = "card test",
            CreditLimit = 1000m,
            ClosingDay = 10,
            DueDay = 17,
            DefaultWalletId = second.Id,
            IsActive = true
        });
        await context.SaveChangesAsync();

        Assert.False(await s3.ArchiveAsync(second.Id, user.Id));
        Assert.True(n3.TemNotificacao());

        // 4. Reassign card to defaultWallet -> now archive succeeds
        var card = await context.CreditCards.FirstAsync();
        card.DefaultWalletId = defaultWallet.Id;
        await context.SaveChangesAsync();

        var n4 = new Notificador();
        var s4 = CreateService(context, n4);
        Assert.True(await s4.ArchiveAsync(second.Id, user.Id));
        Assert.False(n4.TemNotificacao());

        var activeWallets = await s4.GetActiveWalletsAsync(user.Id);
        Assert.Single(activeWallets);
    }
}
