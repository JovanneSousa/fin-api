using Fin.Domain.Enums;
using Fin.Domain.Exceptions;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Application.UnitTests
{
    public class UnitOfWorkTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<ApiDbContext> _options;

        public UnitOfWorkTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            _options = new DbContextOptionsBuilder<ApiDbContext>()
                .UseSqlite(_connection)
                .Options;

            using var ctx = new ApiDbContext(_options);
            ctx.Database.EnsureCreated();
        }

        public void Dispose()
        {
            _connection.Dispose();
        }

        private async Task SeedBaseCatalogAsync(ApiDbContext context)
        {
            context.Usuarios.Add(new Usuario { Id = "u-1", Nome = "User 1", Email = "u1@fin.local" });
            context.Icon.AddRange(
                new Icon { Id = "i-default", Name = "Default", Url = "default" },
                new Icon { Id = "i-custom", Name = "Custom", Url = "custom" });
            context.Cor.AddRange(
                new Cor { Id = "c-default", Url = "#000000" },
                new Cor { Id = "c-custom", Url = "#FFFFFF" });
            context.Categories.Add(new Categoria
            {
                Id = "cat-default",
                Name = "Alimentação",
                Type = TransacaoType.Despesa,
                IsDefault = true,
                IconId = "i-default",
                CorId = "c-default"
            });
            await context.SaveChangesAsync();
        }

        [Fact]
        public async Task ExecuteInTransactionAsync_WhenNoNotification_CommitsAllRepositoryOperations()
        {
            using var context = new ApiDbContext(_options);
            await SeedBaseCatalogAsync(context);

            var notificador = new Notificador();
            var uow = new UnitOfWork(context, notificador);
            var repo = new CategoriaRepository(context);

            var ok = await uow.ExecuteInTransactionAsync(async () =>
            {
                await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-custom");
                await repo.UpsertCorPersonalizadaAsync("u-1", "cat-default", "c-custom");
                return true;
            });

            Assert.True(ok);
            Assert.False(notificador.TemNotificacao());

            using var verifyCtx = new ApiDbContext(_options);
            var iconOverride = await verifyCtx.IconeCategoriaUsuarios.SingleOrDefaultAsync(x => x.UserId == "u-1" && x.CategoriaId == "cat-default");
            var corOverride = await verifyCtx.CorCategoriaUsuarios.SingleOrDefaultAsync(x => x.UserId == "u-1" && x.CategoriaId == "cat-default");
            Assert.NotNull(iconOverride);
            Assert.Equal("i-custom", iconOverride.IconId);
            Assert.NotNull(corOverride);
            Assert.Equal("c-custom", corOverride.CorId);
        }

        [Fact]
        public async Task ExecuteInTransactionAsync_WhenBusinessNotificationOccurs_RollsBackEarlierCommittedStep()
        {
            using var context = new ApiDbContext(_options);
            await SeedBaseCatalogAsync(context);

            var notificador = new Notificador();
            var uow = new UnitOfWork(context, notificador);
            var repo = new CategoriaRepository(context);

            var ok = await uow.ExecuteInTransactionAsync(async () =>
            {
                await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-custom");
                notificador.Handle("Falha de validação na etapa 2");
                return false;
            });

            Assert.False(ok);
            Assert.True(notificador.TemNotificacao());

            using var verifyCtx = new ApiDbContext(_options);
            var iconOverride = await verifyCtx.IconeCategoriaUsuarios.SingleOrDefaultAsync(x => x.UserId == "u-1" && x.CategoriaId == "cat-default");
            Assert.Null(iconOverride);
        }

        [Fact]
        public async Task ExecuteInTransactionAsync_WhenSecondStepThrowsDatabaseException_RollsBackFirstStep()
        {
            using var context = new ApiDbContext(_options);
            await SeedBaseCatalogAsync(context);

            var notificador = new Notificador();
            var uow = new UnitOfWork(context, notificador);
            var repo = new CategoriaRepository(context);

            await Assert.ThrowsAsync<DatabaseException>(() =>
                uow.ExecuteInTransactionAsync(async () =>
                {
                    await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-custom");
                    // CorId inexistente dispara erro de FK -> DatabaseException
                    await repo.UpsertCorPersonalizadaAsync("u-1", "cat-default", "cor-inexistente");
                    return true;
                }));

            using var verifyCtx = new ApiDbContext(_options);
            var iconOverride = await verifyCtx.IconeCategoriaUsuarios.SingleOrDefaultAsync(x => x.UserId == "u-1" && x.CategoriaId == "cat-default");
            Assert.Null(iconOverride);
        }

        [Fact]
        public async Task ExecuteInTransactionAsync_WhenNested_ReusesOuterTransaction()
        {
            using var context = new ApiDbContext(_options);
            await SeedBaseCatalogAsync(context);

            var notificador = new Notificador();
            var uow = new UnitOfWork(context, notificador);
            var repo = new CategoriaRepository(context);

            var ok = await uow.ExecuteInTransactionAsync(async () =>
            {
                await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-custom");
                return await uow.ExecuteInTransactionAsync(async () =>
                {
                    await repo.UpsertCorPersonalizadaAsync("u-1", "cat-default", "c-custom");
                    return true;
                });
            });

            Assert.True(ok);

            using var verifyCtx = new ApiDbContext(_options);
            Assert.Equal(1, await verifyCtx.IconeCategoriaUsuarios.CountAsync());
            Assert.Equal(1, await verifyCtx.CorCategoriaUsuarios.CountAsync());
        }

        [Fact]
        public async Task UpsertAndRemoveOverrides_WithCompositeKey_UpdatesInPlaceAndRemovesCleanly()
        {
            using var context = new ApiDbContext(_options);
            await SeedBaseCatalogAsync(context);

            var repo = new CategoriaRepository(context);

            // Insert override
            await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-custom");
            // Update in place (PK = UserId, CategoriaId)
            await repo.UpsertIconePersonalizadoAsync("u-1", "cat-default", "i-default");
            // Confirm only 1 row exists
            Assert.Equal(1, await context.IconeCategoriaUsuarios.CountAsync());
            var updated = await context.IconeCategoriaUsuarios.SingleAsync();
            Assert.Equal("i-default", updated.IconId);

            // Remove override
            await repo.RemoverIconePersonalizadoAsync("u-1", "cat-default");
            Assert.Equal(0, await context.IconeCategoriaUsuarios.CountAsync());
        }
    }
}
