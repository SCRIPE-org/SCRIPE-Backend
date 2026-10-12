using PartyKernel.Domain.Entities;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// /// PartyKernel module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class PartyKernelDbContext : BaseDbContext
{
    public PartyKernelDbContext(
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
    public DbSet<Party> Parties => Set<Party>();
    public DbSet<PartyTenantUsage> PartyTenantUsages => Set<PartyTenantUsage>();
    public DbSet<PartyPersonCreateReceipt> PartyPersonCreateReceipts => Set<PartyPersonCreateReceipt>();
    public DbSet<PartyOrganizationCreateReceipt> PartyOrganizationCreateReceipts => Set<PartyOrganizationCreateReceipt>();
    public DbSet<ContactPointCreateReceipt> ContactPointCreateReceipts => Set<ContactPointCreateReceipt>();
    public DbSet<PartyPerson> PartyPeople => Set<PartyPerson>();
    public DbSet<PartyOrganization> PartyOrganizations => Set<PartyOrganization>();
    public DbSet<PartyRole> PartyRoles => Set<PartyRole>();
    public DbSet<ContactPoint> ContactPoints => Set<ContactPoint>();
    public DbSet<PartyRelationship> PartyRelationships => Set<PartyRelationship>();
    public DbSet<MergeCandidate> MergeCandidates => Set<MergeCandidate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PartyKernelDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
