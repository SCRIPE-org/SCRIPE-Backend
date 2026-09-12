using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using ResourceSchedulingBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence;

/// <summary>
/// /// ResourceSchedulingBooking module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class ResourceSchedulingBookingDbContext : BaseDbContext
{
    public ResourceSchedulingBookingDbContext(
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

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<SchedulableResource> SchedulableResources => Set<SchedulableResource>();
    public DbSet<AvailabilityCalendar> AvailabilityCalendars => Set<AvailabilityCalendar>();
    public DbSet<AvailabilityWindow> AvailabilityWindows => Set<AvailabilityWindow>();
    public DbSet<AvailabilityException> AvailabilityExceptions => Set<AvailabilityException>();
    public DbSet<Blackout> Blackouts => Set<Blackout>();
    public DbSet<MaintenanceBlock> MaintenanceBlocks => Set<MaintenanceBlock>();

    // ── Slice B: booking lifecycle core ────────────────────
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<BookingRequest> BookingRequests => Set<BookingRequest>();
    public DbSet<BookingHold> BookingHolds => Set<BookingHold>();
    public DbSet<ResourceCapacityBucket> ResourceCapacityBuckets => Set<ResourceCapacityBucket>();
    public DbSet<CapacityLedgerEntry> CapacityLedgerEntries => Set<CapacityLedgerEntry>();
    public DbSet<BookingStatusHistory> BookingStatusHistories => Set<BookingStatusHistory>();
    public DbSet<BookingIdempotencyRecord> BookingIdempotencyRecords => Set<BookingIdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ResourceSchedulingBookingDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
        ApplyCapacityBucketInvariant(modelBuilder);
    }

    /// <summary>
    /// VEN-02's database-level backstop: a capacity bucket may never hold negative consumed
    /// quantity. The CAS protocol in <c>CapacityBucketAllocator</c> keeps this true in the happy
    /// path, but every compensating write it performs is application logic, and a defect there
    /// would silently manufacture free capacity — the failure mode is invisible in application
    /// code and permanent in data, which is exactly what a CHECK constraint is for. Before this,
    /// <c>HasCheckConstraint</c> appeared nowhere in the backend and nothing bounded the column
    /// at any level.
    ///
    /// Declared here rather than in <c>ResourceCapacityBucketConfiguration</c> because the SQL
    /// body is raw and must name the PHYSICAL column, which differs per provider
    /// (<c>ConsumedQuantity</c> / <c>consumed_quantity</c> / <c>CONSUMED_QUANTITY</c> — see
    /// <c>DatabaseConventions.ConvertColumnName</c>). Entity configurations are shared across all
    /// three provider contexts, so a literal there would be correct on at most one of them. Running
    /// after <c>base.OnModelCreating</c> means the name has already been resolved, so it is read
    /// back from the model rather than restated — the convention stays the single source of truth.
    ///
    /// Only the lower bound is enforceable here: the upper bound is
    /// <c>CapacityPolicy.MaxConcurrentUsage</c>, which lives on <c>SchedulableResource</c> in a
    /// different table, and a CHECK constraint cannot span tables.
    /// </summary>
    private void ApplyCapacityBucketInvariant(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ResourceCapacityBucket>();

        var column = entity.Metadata
            .FindProperty(nameof(ResourceCapacityBucket.ConsumedQuantity))!
            .GetColumnName();

        // PostgreSQL and Oracle both delimit with double quotes; SQL Server uses brackets.
        var quoted = Provider == DatabaseProvider.SqlServer ? $"[{column}]" : $"\"{column}\"";

        entity.ToTable(t => t.HasCheckConstraint(
            "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
            $"{quoted} >= 0"));
    }
}