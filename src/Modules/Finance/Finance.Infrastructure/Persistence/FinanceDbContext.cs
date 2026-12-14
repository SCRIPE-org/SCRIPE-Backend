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
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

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
    public DbSet<CustomerInvoiceAdjustment> CustomerInvoiceAdjustments =>
        Set<CustomerInvoiceAdjustment>();
    public DbSet<RecordedPayment> RecordedPayments => Set<RecordedPayment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<PaymentAllocationLine> PaymentAllocationLines => Set<PaymentAllocationLine>();
    public DbSet<PaymentReceipt> PaymentReceipts => Set<PaymentReceipt>();
    public DbSet<PaymentRefund> PaymentRefunds => Set<PaymentRefund>();
    public DbSet<PaymentRefundLine> PaymentRefundLines => Set<PaymentRefundLine>();
    public DbSet<AccountingAccount> AccountingAccounts => Set<AccountingAccount>();
    public DbSet<AccountingTreeGuard> AccountingTreeGuards => Set<AccountingTreeGuard>();
    public DbSet<AccountingPeriod> AccountingPeriods => Set<AccountingPeriod>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpenseLine> ExpenseLines => Set<ExpenseLine>();
    public DbSet<ExpenseAttachment> ExpenseAttachments => Set<ExpenseAttachment>();
    public DbSet<ExpenseHistory> ExpenseHistories => Set<ExpenseHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
