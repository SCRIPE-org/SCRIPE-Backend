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
    /// Override schema - null means use provider default (dbo for SQL Server).
    /// Set to a specific value if this module uses a custom schema.
    /// </summary>
    protected override string? Schema => null;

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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
