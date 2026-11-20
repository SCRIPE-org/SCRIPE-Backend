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
    /// <summary>Initializes a new instance of the <see cref="VenueDbContext"/> class.</summary>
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
    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<VenueProfile> VenueProfiles => Set<VenueProfile>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<Facility> Facilities => Set<Facility>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<FacilityResourceProfile> FacilityResourceProfiles =>
        Set<FacilityResourceProfile>();

    // ── Scheduling & Resources ──
    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<SchedulableResource> SchedulableResources => Set<SchedulableResource>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<AvailabilityCalendar> AvailabilityCalendars => Set<AvailabilityCalendar>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<AvailabilityWindow> AvailabilityWindows => Set<AvailabilityWindow>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<AvailabilityException> AvailabilityExceptions => Set<AvailabilityException>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<Blackout> Blackouts => Set<Blackout>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<MaintenanceBlock> MaintenanceBlocks => Set<MaintenanceBlock>();

    // ── Booking Lifecycle Core ──
    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<Reservation> Reservations => Set<Reservation>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<BookingRequest> BookingRequests => Set<BookingRequest>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<BookingHold> BookingHolds => Set<BookingHold>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<ResourceCapacityBucket> ResourceCapacityBuckets => Set<ResourceCapacityBucket>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<CapacityLedgerEntry> CapacityLedgerEntries => Set<CapacityLedgerEntry>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<BookingStatusHistory> BookingStatusHistories => Set<BookingStatusHistory>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
    public DbSet<BookingIdempotencyRecord> BookingIdempotencyRecords =>
        Set<BookingIdempotencyRecord>();

    /// <summary>Gets the entity set mapped in the <c>venue</c> schema.</summary>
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

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        UpdateRowVersions();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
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
