using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence;

/// <summary>
/// /// Finance module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class FinanceDbContext : BaseDbContext
{
    public FinanceDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Finance";

    /// <summary>
    /// Dedicated schema for the Finance module (default: "finance").
    /// </summary>
    protected override string? Schema => base.Schema ?? "finance";

    public DbSet<CustomerInvoice> CustomerInvoices => Set<CustomerInvoice>();
    public DbSet<CustomerInvoiceLine> CustomerInvoiceLines => Set<CustomerInvoiceLine>();
    public DbSet<CustomerInvoiceAdjustment> CustomerInvoiceAdjustments => Set<CustomerInvoiceAdjustment>();
    public DbSet<RecordedPayment> RecordedPayments => Set<RecordedPayment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<PaymentReceipt> PaymentReceipts => Set<PaymentReceipt>();
    public DbSet<PaymentRefund> PaymentRefunds => Set<PaymentRefund>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Temporary SQL Server model transition used only to let the SCRIPE
        // migration generator record the pre-ADR-011 snapshot state.
        if (Provider == DatabaseProvider.SqlServer && !IncludeOutboxInMigrations)
        {
            modelBuilder.Ignore<Core.Infrastructure.Outbox.OutboxMessage>();
            modelBuilder.Ignore<Core.Infrastructure.Outbox.InboxMessage>();
        }

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
