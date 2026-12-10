using Core.Application.Abstractions;
using Core.Application.Search;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence.Entities;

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
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "OrganizationCore";

    /// <summary>
    /// Dedicated schema for the OrganizationCore module (default: "organizationcore").
    /// </summary>
    protected override string? Schema => base.Schema ?? "organizationcore";

    // DbSets will be added here as entities are created
    // public DbSet<{Entity}> {Entities} => Set<{Entity}>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchSearchTerm> BranchSearchTerms => Set<BranchSearchTerm>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMembership> TeamMemberships => Set<TeamMembership>();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await SynchronizeBranchSearchTermsAsync(cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        SynchronizeBranchSearchTermsAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges();
    }

    private async Task SynchronizeBranchSearchTermsAsync(CancellationToken cancellationToken)
    {
        ChangeTracker.DetectChanges();
        var entries = ChangeTracker
            .Entries<Branch>()
            .Where(entry =>
                entry.State == EntityState.Added
                || (
                    entry.State == EntityState.Modified
                    && (
                        entry.Property(branch => branch.Name).IsModified
                        || entry.Property(branch => branch.TenantId).IsModified
                        || entry.Property(branch => branch.IsDeleted).IsModified
                        || entry.Property(branch => branch.NormalizedSearchName).IsModified
                        || entry.Property(branch => branch.SearchProfileVersion).IsModified
                    )
                )
            )
            .ToArray();

        if (entries.Length == 0)
        {
            return;
        }

        var branchIds = entries.Select(entry => entry.Entity.Id).ToArray();
        foreach (
            var trackedTerm in ChangeTracker
                .Entries<BranchSearchTerm>()
                .Where(term => branchIds.Contains(term.Entity.BranchId))
                .ToArray()
        )
        {
            trackedTerm.State = EntityState.Detached;
        }

        var existingTerms = await BranchSearchTerms
            .IgnoreQueryFilters()
            .Where(term => branchIds.Contains(term.BranchId))
            .ToListAsync(cancellationToken);
        BranchSearchTerms.RemoveRange(existingTerms);

        foreach (var entry in entries)
        {
            var branch = entry.Entity;
            var normalized = MultilingualSearchNormalizer.TryNormalize(
                branch.Name,
                out var searchName
            )
                ? searchName
                : new NormalizedSearchText(
                    MultilingualSearchNormalizer.CurrentProfileVersion,
                    string.Empty,
                    Array.Empty<string>()
                );

            branch.NormalizedSearchName = normalized.Value;
            branch.SearchProfileVersion = MultilingualSearchNormalizer.CurrentProfileVersion;
            entry.Property<int?>("CandidateIndexVersion").CurrentValue =
                BranchSearchCandidateTerms.CurrentIndexVersion;
            if (entry.State == EntityState.Modified)
            {
                entry.Property(entity => entity.NormalizedSearchName).IsModified = true;
                entry.Property(entity => entity.SearchProfileVersion).IsModified = true;
                entry.Property<int?>("CandidateIndexVersion").IsModified = true;
            }

            if (branch.IsDeleted)
            {
                continue;
            }

            var terms = BranchSearchCandidateTerms
                .BuildVersionedIndexTerms(branch.Name)
                .SelectMany(profile =>
                    profile.Terms.Select(term => new BranchSearchTerm
                    {
                        BranchId = branch.Id,
                        TenantId = branch.TenantId,
                        ProfileVersion = profile.ProfileVersion,
                        Term = term,
                    })
                )
                .ToArray();
            BranchSearchTerms.AddRange(terms);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrganizationCoreDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
