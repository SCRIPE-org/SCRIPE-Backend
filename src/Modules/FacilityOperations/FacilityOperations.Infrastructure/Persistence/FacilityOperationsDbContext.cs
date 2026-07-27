using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using FacilityOperations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FacilityOperations.Infrastructure.Persistence;

/// <summary>
    /// /// FacilityOperations module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class FacilityOperationsDbContext : BaseDbContext
{
public FacilityOperationsDbContext(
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
public DbSet<VenueProfile> VenueProfiles => Set<VenueProfile>();
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<FacilityResourceProfile> FacilityResourceProfiles => Set<FacilityResourceProfile>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(FacilityOperationsDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                }
                }