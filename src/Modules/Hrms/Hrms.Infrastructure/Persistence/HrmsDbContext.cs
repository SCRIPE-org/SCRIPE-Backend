using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
    /// /// Hrms module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class HrmsDbContext : BaseDbContext
{
public HrmsDbContext(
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
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<EmploymentRecord> EmploymentRecords => Set<EmploymentRecord>();
    public DbSet<StaffAssignment> StaffAssignments => Set<StaffAssignment>();
    public DbSet<StaffCompetency> StaffCompetencies => Set<StaffCompetency>();
    public DbSet<Qualification> Qualifications => Set<Qualification>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<StaffAvailability> StaffAvailabilities => Set<StaffAvailability>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrmsDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                }
                }