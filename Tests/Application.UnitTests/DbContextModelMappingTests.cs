using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Application.UnitTests
{
    public class DbContextModelMappingTests
    {
        private static ApiDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<ApiDbContext>()
                .UseNpgsql("Host=localhost;Database=fin_model_tests;Username=postgres;Password=postgres")
                .Options;

            return new ApiDbContext(options);
        }

        private static IModel GetDesignTimeModel(ApiDbContext context)
            => context.GetService<IDesignTimeModel>().Model;

        [Fact]
        public void Transacao_ShouldNotHaveShadowPropertyUsuarioId_AndShouldMapUserIdForeignKey()
        {
            using var context = CreateContext();
            var entityType = context.Model.FindEntityType(typeof(Transacao));

            Assert.NotNull(entityType);
            Assert.Null(entityType.FindProperty("UsuarioId"));
            Assert.DoesNotContain(entityType.GetProperties(), p => p.IsShadowProperty());

            var userFk = entityType.GetForeignKeys()
                .SingleOrDefault(fk => fk.PrincipalEntityType.ClrType == typeof(Usuario));

            Assert.NotNull(userFk);
            Assert.Equal(new[] { nameof(Transacao.UserId) }, userFk.Properties.Select(p => p.Name).ToArray());
            Assert.Equal(DeleteBehavior.Cascade, userFk.DeleteBehavior);
            Assert.True(userFk.IsRequired);
        }

        [Fact]
        public void Transacao_ShouldConfigureNumericPrecision_AndDeleteBehaviors()
        {
            using var context = CreateContext();
            var entityType = context.Model.FindEntityType(typeof(Transacao))!;

            var valorProp = entityType.FindProperty(nameof(Transacao.Valor))!;
            Assert.Equal(18, valorProp.GetPrecision());
            Assert.Equal(2, valorProp.GetScale());

            var tituloProp = entityType.FindProperty(nameof(Transacao.Titulo))!;
            Assert.Equal(255, tituloProp.GetMaxLength());
            Assert.False(tituloProp.IsNullable);

            var categoriaFk = entityType.GetForeignKeys()
                .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Categoria));
            Assert.Equal(DeleteBehavior.Restrict, categoriaFk.DeleteBehavior);
            Assert.True(categoriaFk.IsRequired);

            var parentFk = entityType.GetForeignKeys()
                .Single(fk => fk.Properties.Any(p => p.Name == nameof(Transacao.ParentTransactionId)));
            Assert.Equal(DeleteBehavior.Cascade, parentFk.DeleteBehavior);
            Assert.False(parentFk.IsRequired);

            var relatedFk = entityType.GetForeignKeys()
                .Single(fk => fk.Properties.Any(p => p.Name == nameof(Transacao.RelatedTransactionId)));
            Assert.Equal(DeleteBehavior.Restrict, relatedFk.DeleteBehavior);
            Assert.False(relatedFk.IsRequired);
        }

        [Fact]
        public void Transacao_ShouldConfigureCompositeCoveringIndex_AndCategoryLookupIndex()
        {
            using var context = CreateContext();
            var entityType = GetDesignTimeModel(context).FindEntityType(typeof(Transacao))!;

            var periodIndex = entityType.GetIndexes()
                .SingleOrDefault(i => i.GetDatabaseName() == "IX_Transactions_UserId_DataMovimentacao");

            Assert.NotNull(periodIndex);
            Assert.Equal(
                new[] { nameof(Transacao.UserId), nameof(Transacao.DataMovimentacao) },
                periodIndex.Properties.Select(p => p.Name).ToArray());

            var includedProperties = periodIndex.GetIncludeProperties();
            Assert.NotNull(includedProperties);
            Assert.Equal(
                new[] { nameof(Transacao.Type), nameof(Transacao.Valor), nameof(Transacao.Status), nameof(Transacao.Nature) },
                includedProperties.ToArray());

            var catIndex = entityType.GetIndexes()
                .SingleOrDefault(i => i.GetDatabaseName() == "IX_Transactions_UserId_CategoriaId");
            Assert.NotNull(catIndex);
            Assert.Equal(
                new[] { nameof(Transacao.UserId), nameof(Transacao.CategoriaId) },
                catIndex.Properties.Select(p => p.Name).ToArray());
        }

        [Fact]
        public void CategoriaOverrides_ShouldUseCompositeKeyUserIdAndCategoriaId_WithRestrictOnCatalogFk()
        {
            using var context = CreateContext();

            var corOverride = context.Model.FindEntityType(typeof(CorCategoriaUsuario))!;
            Assert.Equal(
                new[] { nameof(CorCategoriaUsuario.UserId), nameof(CorCategoriaUsuario.CategoriaId) },
                corOverride.FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray());
            var corFk = corOverride.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Cor));
            Assert.Equal(DeleteBehavior.Restrict, corFk.DeleteBehavior);

            var iconeOverride = context.Model.FindEntityType(typeof(IconeCategoriaUsuario))!;
            Assert.Equal(
                new[] { nameof(IconeCategoriaUsuario.UserId), nameof(IconeCategoriaUsuario.CategoriaId) },
                iconeOverride.FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray());
            var iconFk = iconeOverride.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Icon));
            Assert.Equal(DeleteBehavior.Restrict, iconFk.DeleteBehavior);
        }

        [Fact]
        public void Categoria_ShouldConfigureUserIdIndex_AndOptionalUserForeignKey()
        {
            using var context = CreateContext();
            var entityType = context.Model.FindEntityType(typeof(Categoria))!;

            var index = entityType.GetIndexes()
                .SingleOrDefault(i => i.GetDatabaseName() == "IX_Categories_UserId_IsDefault");
            Assert.NotNull(index);
            Assert.Equal(
                new[] { nameof(Categoria.UserId), nameof(Categoria.IsDefault) },
                index.Properties.Select(p => p.Name).ToArray());

            var userFk = entityType.GetForeignKeys()
                .SingleOrDefault(fk => fk.PrincipalEntityType.ClrType == typeof(Usuario));
            Assert.NotNull(userFk);
            Assert.False(userFk.IsRequired);
            Assert.Equal(DeleteBehavior.Cascade, userFk.DeleteBehavior);
        }

        [Fact]
        public void Phase4Entities_ShouldConfigureUniqueIndexes_CompositeKeys_AndPrecisions()
        {
            using var context = CreateContext();

            var budgetEntity = context.Model.FindEntityType(typeof(CategoryBudget))!;
            var budgetUnique = budgetEntity.GetIndexes()
                .SingleOrDefault(i => i.GetDatabaseName() == "UX_CategoryBudgets_UserId_CategoryId_Competence");
            Assert.NotNull(budgetUnique);
            Assert.True(budgetUnique!.IsUnique);
            Assert.Equal(18, budgetEntity.FindProperty(nameof(CategoryBudget.PlannedAmount))!.GetPrecision());
            Assert.Equal(2, budgetEntity.FindProperty(nameof(CategoryBudget.PlannedAmount))!.GetScale());

            var ruleEntity = context.Model.FindEntityType(typeof(AllocationRule))!;
            var ruleUnique = ruleEntity.GetIndexes()
                .SingleOrDefault(i => i.GetDatabaseName() == "UX_AllocationRules_UserId");
            Assert.NotNull(ruleUnique);
            Assert.True(ruleUnique!.IsUnique);

            var allocOverride = context.Model.FindEntityType(typeof(UserCategoryAllocation))!;
            Assert.Equal(
                new[] { nameof(UserCategoryAllocation.UserId), nameof(UserCategoryAllocation.CategoryId) },
                allocOverride.FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray());

            var goalEntity = context.Model.FindEntityType(typeof(FinancialGoal))!;
            Assert.Equal(18, goalEntity.FindProperty(nameof(FinancialGoal.TargetAmount))!.GetPrecision());
            Assert.Equal(2, goalEntity.FindProperty(nameof(FinancialGoal.TargetAmount))!.GetScale());
            var goalWalletFk = goalEntity.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Wallet));
            Assert.Equal(DeleteBehavior.SetNull, goalWalletFk.DeleteBehavior);

            var contribEntity = context.Model.FindEntityType(typeof(GoalContribution))!;
            Assert.Equal(18, contribEntity.FindProperty(nameof(GoalContribution.Amount))!.GetPrecision());
            var contribGoalFk = contribEntity.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(FinancialGoal));
            Assert.Equal(DeleteBehavior.Cascade, contribGoalFk.DeleteBehavior);
        }
    }
}
