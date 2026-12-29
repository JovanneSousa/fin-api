using Fin.Infra.Data;
using Fin.Infra.Notificacoes;
using Fin.Infra.Repositories;
using Fin.Application.Services;
using Fin.Application.Services.Shared;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Interfaces.Services;
using Fin.API.Extensions;
using Fin.API.Handlers;
using Fin.Application.Notificacoes;

namespace Fin.Api.Configuration
{
    public static class DiConfig
    {
        public static IServiceCollection AddDiConfig(this IServiceCollection services)
        {
            services.AddMemoryCache();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<ICategoryValidator, CategoryValidator>();
            services.AddScoped<IFallbackCategoryResolver, FallbackCategoryResolver>();
            services.AddScoped<IWalletResolver, WalletResolver>();
            services.AddScoped<IInvoiceAllocationService, InvoiceAllocationService>();
            services.AddScoped<ITransacaoRepository, TransacaoRepository>();
            services.AddScoped<ITransacaoService, TransactionService>();
            services.AddScoped<ICategoriaRepository, CategoriaRepository>();
            services.AddScoped<ICategoriaService, CategoriaService>();
            services.AddScoped<IWalletRepository, WalletRepository>();
            services.AddScoped<IWalletService, WalletService>();
            services.AddScoped<IWalletReserveService, WalletReserveService>();
            services.AddScoped<IInstallmentPlanRepository, InstallmentPlanRepository>();
            services.AddScoped<IInstallmentService, InstallmentService>();
            services.AddScoped<IRecurrenceRuleRepository, RecurrenceRuleRepository>();
            services.AddScoped<IRecurrenceService, RecurrenceService>();
            services.AddScoped<ICreditCardRepository, CreditCardRepository>();
            services.AddScoped<ICreditCardService, CreditCardService>();
            services.AddScoped<IInvoiceRepository, InvoiceRepository>();
            services.AddScoped<IInvoiceService, InvoiceService>();
            services.AddScoped<IMonthlySnapshotRepository, MonthlySnapshotRepository>();
            services.AddScoped<IReportQueryRepository, ReportQueryRepository>();
            services.AddScoped<IMonthlySnapshotService, MonthlySnapshotService>();
            services.AddScoped<IPatrimonyReportService, PatrimonyReportService>();
            services.AddScoped<IAnalyticsReportService, AnalyticsReportService>();
            services.AddScoped<ICategoryBudgetRepository, CategoryBudgetRepository>();
            services.AddScoped<IAllocationRuleRepository, AllocationRuleRepository>();
            services.AddScoped<IFinancialGoalRepository, FinancialGoalRepository>();
            services.AddScoped<IBudgetService, BudgetService>();
            services.AddScoped<IAllocationRuleService, AllocationRuleService>();
            services.AddScoped<IGoalService, GoalService>();
            services.AddScoped<INotificador, Notificador>();
            services.AddScoped<IUser, AspNetUser>();
            services.AddScoped<IUsuarioRepository, UsuarioRepository>();
            services.AddScoped<IUsuarioService, UsuarioService>();

            services.AddHostedService<RecurrenceGenerationHostedService>();
            services.AddHostedService<MonthlySnapshotHostedService>();
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

            return services;
        }
    }
}
