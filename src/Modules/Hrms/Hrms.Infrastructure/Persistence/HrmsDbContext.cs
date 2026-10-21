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
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Hrms";

    /// <summary>
    /// Dedicated schema for the Hrms module (default: "hrms").
    /// </summary>
    protected override string? Schema => base.Schema ?? "hrms";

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
        modelBuilder.Ignore<Core.Infrastructure.Outbox.OutboxMessage>();
        modelBuilder.Ignore<Core.Infrastructure.Outbox.InboxMessage>();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrmsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
