using OrganizationCore.Domain.Entities;
﻿using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace OrganizationCore.Infrastructure.Persistence;

/// <summary>
    /// /// OrganizationCore module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class OrganizationCoreDbContext : BaseDbContext
{
public OrganizationCoreDbContext(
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

        // DbSets will be added here as entities are created
        // public DbSet<{Entity}> {Entities} => Set<{Entity}>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Team> Teams => Set<Team>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrganizationCoreDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                }
                }