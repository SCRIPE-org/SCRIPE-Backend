using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Sovereign Venue module database context consolidating physical facility operations
/// and resource scheduling/booking lifecycle.
/// </summary>
public abstract class VenueDbContext : BaseDbContext
{
    public VenueDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Venue";

    /// <summary>
    /// Dedicated schema for the Venue module (default: "venue").
    /// </summary>
    protected override string? Schema => base.Schema ?? "venue";

    // ── Physical Facilities & Venues ──
    public DbSet<VenueProfile> VenueProfiles => Set<VenueProfile>();
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<FacilityResourceProfile> FacilityResourceProfiles =>
        Set<FacilityResourceProfile>();

    // ── Scheduling & Resources ──
    public DbSet<SchedulableResource> SchedulableResources => Set<SchedulableResource>();
    public DbSet<AvailabilityCalendar> AvailabilityCalendars => Set<AvailabilityCalendar>();
    public DbSet<AvailabilityWindow> AvailabilityWindows => Set<AvailabilityWindow>();
    public DbSet<AvailabilityException> AvailabilityExceptions => Set<AvailabilityException>();
    public DbSet<Blackout> Blackouts => Set<Blackout>();
    public DbSet<MaintenanceBlock> MaintenanceBlocks => Set<MaintenanceBlock>();

    // ── Booking Lifecycle Core ──
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<BookingRequest> BookingRequests => Set<BookingRequest>();
    public DbSet<BookingHold> BookingHolds => Set<BookingHold>();
    public DbSet<ResourceCapacityBucket> ResourceCapacityBuckets => Set<ResourceCapacityBucket>();
    public DbSet<CapacityLedgerEntry> CapacityLedgerEntries => Set<CapacityLedgerEntry>();
    public DbSet<BookingStatusHistory> BookingStatusHistories => Set<BookingStatusHistory>();
    public DbSet<BookingIdempotencyRecord> BookingIdempotencyRecords =>
        Set<BookingIdempotencyRecord>();
    public DbSet<GuestReservationAccess> GuestReservationAccesses => Set<GuestReservationAccess>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VenueDbContext).Assembly);

        // SQL Server owns native rowversion values. PostgreSQL and Oracle store byte[]
        // concurrency tokens as ordinary columns, so mark every mapped RowVersion property
        // application-managed (not just the four aggregate roots implementing IHasRowVersion).
        if (Provider != DatabaseProvider.SqlServer)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var rowVersion = entityType.FindProperty(nameof(IHasRowVersion.RowVersion));
                if (rowVersion?.ClrType == typeof(byte[]))
                {
                    rowVersion.IsConcurrencyToken = true;
                    rowVersion.ValueGenerated = Microsoft
                        .EntityFrameworkCore
                        .Metadata
                        .ValueGenerated
                        .Never;
                }
            }
        }

        ApplyTenantFilters(modelBuilder);
        ApplyCapacityBucketInvariant(modelBuilder);
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, Schema);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        UpdateRowVersions();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        UpdateRowVersions();
        return base.SaveChanges();
    }

    private void UpdateRowVersions()
    {
        if (Provider == DatabaseProvider.SqlServer)
        {
            return;
        }

        var entries = ChangeTracker
            .Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified);

        foreach (var entry in entries)
        {
            var rowVersion = entry.Metadata.FindProperty(nameof(IHasRowVersion.RowVersion));
            if (rowVersion?.ClrType == typeof(byte[]))
            {
                entry.Property(rowVersion.Name).CurrentValue = Guid.NewGuid().ToByteArray();
            }
        }
    }

    private void ApplyCapacityBucketInvariant(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ResourceCapacityBucket>();

        var column = entity
            .Metadata.FindProperty(nameof(ResourceCapacityBucket.ConsumedQuantity))!
            .GetColumnName();

        var quoted = Provider == DatabaseProvider.SqlServer ? $"[{column}]" : $"\"{column}\"";

        entity.ToTable(t =>
            t.HasCheckConstraint(
                "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                $"{quoted} >= 0"
            )
        );
    }
}
