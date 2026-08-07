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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ResourceSchedulingBookingDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}