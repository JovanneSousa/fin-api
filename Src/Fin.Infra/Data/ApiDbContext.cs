using Fin.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Data
{
    public class ApiDbContext : DbContext
    {
        public ApiDbContext(DbContextOptions<ApiDbContext> options) : base(options)
        {
        }

        public DbSet<Transacao> Transactions { get; set; }
        public DbSet<Categoria> Categories { get; set; }
        public DbSet<UserHiddenCategory> UserHiddenCategories { get; set; }
        public DbSet<Icon> Icon { get; set; }
        public DbSet<IconeCategoriaUsuario> IconeCategoriaUsuarios { get; set; }
        public DbSet<Cor> Cor { get; set; }
        public DbSet<CorCategoriaUsuario> CorCategoriaUsuarios { get; set; }
        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Wallet> Wallets { get; set; }
        public DbSet<WalletReserve> WalletReserves { get; set; }
        public DbSet<InstallmentPlan> InstallmentPlans { get; set; }
        public DbSet<RecurrenceRule> RecurrenceRules { get; set; }
        public DbSet<RecurrenceAmountHistory> RecurrenceAmountHistories { get; set; }
        public DbSet<CreditCard> CreditCards { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoicePayment> InvoicePayments { get; set; }
        public DbSet<MonthlySnapshot> MonthlySnapshots { get; set; }
        public DbSet<UserCategoryAllocation> UserCategoryAllocations { get; set; }
        public DbSet<CategoryBudget> CategoryBudgets { get; set; }
        public DbSet<AllocationRule> AllocationRules { get; set; }
        public DbSet<FinancialGoal> FinancialGoals { get; set; }
        public DbSet<GoalContribution> GoalContributions { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ApplyConfigurationsFromAssembly(typeof(ApiDbContext).Assembly);
        }
    }
}
