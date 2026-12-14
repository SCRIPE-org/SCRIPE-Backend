using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Finance.Application;
using Finance.Application.Abstractions;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.BackgroundJobs;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Finance.Infrastructure.Persistence.Seeding;
using Finance.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Infrastructure;

/// <summary>
/// Finance module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Finance module services
    /// </summary>
    public static IServiceCollection AddFinanceModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddFinanceApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            FinanceDbContext,
            SqlServerFinanceDbContext,
            OracleFinanceDbContext,
            PostgreSqlFinanceDbContext
        >(configuration, "Finance");

        // Register Finance context in the outbox processing registry
        services.AddOutboxProcessing<FinanceDbContext>();

        // Register Finance context for durable idempotency receipts
        services.AddModuleReceiptContext<FinanceDbContext>("Finance");

        // Register UnitOfWork for Finance context
        services.AddScoped<IFinanceUnitOfWork, FinanceUnitOfWork>();

        // Register repositories
        services.AddScoped<ICustomerInvoiceRepository, CustomerInvoiceRepository>();
        services.AddScoped<ICustomerInvoiceLineRepository, CustomerInvoiceLineRepository>();
        services.AddScoped<
            ICustomerInvoiceAdjustmentRepository,
            CustomerInvoiceAdjustmentRepository
        >();
        services.AddScoped<IRecordedPaymentRepository, RecordedPaymentRepository>();
        services.AddScoped<IPaymentAllocationRepository, PaymentAllocationRepository>();
        services.AddScoped<IPaymentAllocationLineRepository, PaymentAllocationLineRepository>();
        services.AddScoped<IPaymentReceiptRepository, PaymentReceiptRepository>();
        services.AddScoped<IPaymentRefundRepository, PaymentRefundRepository>();
        services.AddScoped<IPaymentRefundLineRepository, PaymentRefundLineRepository>();
        services.AddScoped<IFinanceAnalyticsRepository, FinanceAnalyticsRepository>();
        services.AddScoped<IAccountingAccountRepository, AccountingAccountRepository>();
        services.AddScoped<IAccountingPeriodRepository, AccountingPeriodRepository>();
        services.AddScoped<IJournalEntryRepository, JournalEntryRepository>();
        services.AddScoped<IExpenseCategoryRepository, ExpenseCategoryRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<
            Core.Application.Abstractions.IFinanceReservationSummaryReader,
            Finance.Infrastructure.Services.FinanceReservationSummaryReader
        >();
        services.AddScoped<
            Core.Application.Abstractions.IFinanceContract,
            Finance.Infrastructure.Services.FinanceContract
        >();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<FinanceSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<FinanceSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new FinanceModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, FinanceModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, FinanceDevDataSeeder>();

        // Register feature, permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        services.AddSingleton<IModuleFeatureProvider, FinanceFeatureProvider>();
        services.AddSingleton<IModulePermissionProvider, FinancePermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, FinanceMenuProvider>();

        return services;
    }
}

/// <summary>
/// Finance module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class FinanceModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Finance", "/api/v1/finance", "1.0");
    }
}
