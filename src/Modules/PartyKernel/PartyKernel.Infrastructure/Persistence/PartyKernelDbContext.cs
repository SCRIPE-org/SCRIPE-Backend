using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Infrastructure.Persistence.Entities;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// /// PartyKernel module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class PartyKernelDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public PartyKernelDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "PartyKernel";

    /// <summary>
    /// Dedicated schema for the PartyKernel module (default: "partykernel").
    /// </summary>
    protected override string? Schema => base.Schema ?? "partykernel";

    // DbSets will be added here as entities are created
    // public DbSet<{Entity}> {Entities} => Set<{Entity}>();
    public DbSet<Party> Parties => Set<Party>();
    public DbSet<PartyTenantUsage> PartyTenantUsages => Set<PartyTenantUsage>();
    public DbSet<PartyPersonCreateReceipt> PartyPersonCreateReceipts =>
        Set<PartyPersonCreateReceipt>();
    public DbSet<PartyOrganizationCreateReceipt> PartyOrganizationCreateReceipts =>
        Set<PartyOrganizationCreateReceipt>();
    public DbSet<ContactPointCreateReceipt> ContactPointCreateReceipts =>
        Set<ContactPointCreateReceipt>();
    public DbSet<PartyPerson> PartyPeople => Set<PartyPerson>();
    public DbSet<PartyOrganization> PartyOrganizations => Set<PartyOrganization>();
    public DbSet<PartyRole> PartyRoles => Set<PartyRole>();
    public DbSet<ContactPoint> ContactPoints => Set<ContactPoint>();
    public DbSet<PartyRelationship> PartyRelationships => Set<PartyRelationship>();
    public DbSet<MergeCandidate> MergeCandidates => Set<MergeCandidate>();
    public DbSet<PartyLookupSearchTerm> PartyLookupSearchTerms => Set<PartyLookupSearchTerm>();

    /// <summary>
    /// Index one bounded batch of existing active typed Parties without changing their canonical
    /// rows or audit timestamps. The marker is written in the same database save as the terms.
    /// </summary>
    public async Task<int> BackfillPartyLookupSearchTermsAsync(
        int batchSize,
        CancellationToken cancellationToken = default
    )
    {
        if (batchSize is < 1 or > 500)
            return 0;

        var roots = await Parties
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(party =>
                !party.IsDeleted
                && party.IsActive
                && (
                    party.Type == Domain.Enums.PartyType.Person
                        && PartyPeople
                            .IgnoreQueryFilters()
                            .Any(person =>
                                person.PartyId == party.Id
                                && !person.IsDeleted
                                && person.IsActive
                                && person.TenantId == party.TenantId
                            )
                    || party.Type == Domain.Enums.PartyType.Organization
                        && PartyOrganizations
                            .IgnoreQueryFilters()
                            .Any(organization =>
                                organization.PartyId == party.Id
                                && !organization.IsDeleted
                                && organization.IsActive
                                && organization.TenantId == party.TenantId
                            )
                )
                && !PartyLookupSearchTerms
                    .IgnoreQueryFilters()
                    .Any(term =>
                        term.PartyId == party.Id
                        && term.FieldKey == PartyLookupSearchCandidateTerms.IndexedMarkerField
                        && term.ProfileVersion == PartyLookupSearchCandidateTerms.IndexVersion
                    )
            )
            .OrderBy(party => party.Id)
            .Take(batchSize)
            .Select(party => new
            {
                party.Id,
                party.TenantId,
                party.Type,
                party.DisplayName,
                Person = party.Type == Domain.Enums.PartyType.Person
                    ? PartyPeople
                        .IgnoreQueryFilters()
                        .Where(person =>
                            person.PartyId == party.Id
                            && !person.IsDeleted
                            && person.IsActive
                            && person.TenantId == party.TenantId
                        )
                        .Select(person => new
                        {
                            person.FullName,
                            person.GivenName,
                            person.MiddleNames,
                            person.FamilyName,
                            person.FirstName,
                            person.LastName,
                        })
                        .FirstOrDefault()
                    : null,
                Organization = party.Type == Domain.Enums.PartyType.Organization
                    ? PartyOrganizations
                        .IgnoreQueryFilters()
                        .Where(organization =>
                            organization.PartyId == party.Id
                            && !organization.IsDeleted
                            && organization.IsActive
                            && organization.TenantId == party.TenantId
                        )
                        .Select(organization => new { organization.LegalName })
                        .FirstOrDefault()
                    : null,
            })
            .ToListAsync(cancellationToken);

        if (roots.Count == 0)
            return 0;

        var terms = new List<PartyLookupSearchTerm>();
        foreach (var party in roots)
        {
            AddSearchTerms(
                terms,
                party.Id,
                party.TenantId,
                party.Type,
                "display",
                party.DisplayName
            );
            if (party.Person is not null)
            {
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "full",
                    party.Person.FullName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "given",
                    party.Person.GivenName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "middle",
                    party.Person.MiddleNames
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "family",
                    party.Person.FamilyName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "first",
                    party.Person.FirstName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "last",
                    party.Person.LastName
                );
            }
            else if (party.Organization is not null)
            {
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "legal",
                    party.Organization.LegalName
                );
            }

            terms.Add(
                new PartyLookupSearchTerm
                {
                    PartyId = party.Id,
                    TenantId = party.TenantId,
                    PartyType = party.Type,
                    FieldKey = PartyLookupSearchCandidateTerms.IndexedMarkerField,
                    ProfileVersion = PartyLookupSearchCandidateTerms.IndexVersion,
                    Term = PartyLookupSearchCandidateTerms.IndexedMarkerTerm,
                }
            );
        }

        await PartyLookupSearchTerms.AddRangeAsync(terms, cancellationToken);
        await base.SaveChangesAsync(cancellationToken);
        return roots.Count;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await SaveChangesAsync(true, cancellationToken);
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        await SynchronizePartyLookupSearchTermsAsync(cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges()
    {
        return SaveChanges(true);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SynchronizePartyLookupSearchTermsAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private async Task SynchronizePartyLookupSearchTermsAsync(CancellationToken cancellationToken)
    {
        ChangeTracker.DetectChanges();
        var partyEntries = ChangeTracker
            .Entries<Party>()
            .Where(entry =>
                entry.State == EntityState.Added
                || entry.State == EntityState.Deleted
                || (
                    entry.State == EntityState.Modified
                    && (
                        entry.Property(party => party.DisplayName).IsModified
                        || entry.Property(party => party.Type).IsModified
                        || entry.Property(party => party.TenantId).IsModified
                        || entry.Property(party => party.IsDeleted).IsModified
                        || entry.Property(party => party.IsActive).IsModified
                    )
                )
            )
            .ToArray();
        var personEntries = ChangeTracker
            .Entries<PartyPerson>()
            .Where(entry =>
                entry.State == EntityState.Added
                || entry.State == EntityState.Deleted
                || (
                    entry.State == EntityState.Modified
                    && (
                        entry.Property(person => person.FullName).IsModified
                        || entry.Property(person => person.FirstName).IsModified
                        || entry.Property(person => person.LastName).IsModified
                        || entry.Property(person => person.GivenName).IsModified
                        || entry.Property(person => person.MiddleNames).IsModified
                        || entry.Property(person => person.FamilyName).IsModified
                        || entry.Property(person => person.TenantId).IsModified
                        || entry.Property(person => person.IsDeleted).IsModified
                        || entry.Property(person => person.IsActive).IsModified
                    )
                )
            )
            .ToArray();
        var organizationEntries = ChangeTracker
            .Entries<PartyOrganization>()
            .Where(entry =>
                entry.State == EntityState.Added
                || entry.State == EntityState.Deleted
                || (
                    entry.State == EntityState.Modified
                    && (
                        entry.Property(organization => organization.LegalName).IsModified
                        || entry.Property(organization => organization.TenantId).IsModified
                        || entry.Property(organization => organization.IsDeleted).IsModified
                        || entry.Property(organization => organization.IsActive).IsModified
                    )
                )
            )
            .ToArray();

        var affectedPartyIds = partyEntries
            .Select(entry => entry.Entity.Id)
            .Concat(personEntries.Select(entry => entry.Entity.PartyId))
            .Concat(organizationEntries.Select(entry => entry.Entity.PartyId))
            .Distinct()
            .ToArray();
        if (affectedPartyIds.Length == 0)
            return;

        foreach (
            var trackedTerm in ChangeTracker
                .Entries<PartyLookupSearchTerm>()
                .Where(entry => affectedPartyIds.Contains(entry.Entity.PartyId))
                .ToArray()
        )
        {
            trackedTerm.State = EntityState.Detached;
        }

        var existingTerms = await PartyLookupSearchTerms
            .IgnoreQueryFilters()
            .Where(term => affectedPartyIds.Contains(term.PartyId))
            .ToListAsync(cancellationToken);
        PartyLookupSearchTerms.RemoveRange(existingTerms);

        var deletedPartyIds = partyEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var deletedPersonPartyIds = personEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.PartyId)
            .ToHashSet();
        var deletedOrganizationPartyIds = organizationEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.PartyId)
            .ToHashSet();

        var trackedPartyIds = ChangeTracker
            .Entries<Party>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.Id))
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var roots = ChangeTracker
            .Entries<Party>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.Id))
            .ToDictionary(entry => entry.Entity.Id, entry => entry.Entity);
        var missingRootIds = affectedPartyIds.Where(id => !trackedPartyIds.Contains(id)).ToArray();
        if (missingRootIds.Length > 0)
        {
            foreach (
                var root in await Parties
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(party => missingRootIds.Contains(party.Id))
                    .ToListAsync(cancellationToken)
            )
                roots[root.Id] = root;
        }

        var trackedPersonPartyIds = ChangeTracker
            .Entries<PartyPerson>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.PartyId))
            .Select(entry => entry.Entity.PartyId)
            .ToHashSet();
        var people = ChangeTracker
            .Entries<PartyPerson>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.PartyId))
            .GroupBy(entry => entry.Entity.PartyId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingPersonIds = affectedPartyIds
            .Where(id => !trackedPersonPartyIds.Contains(id))
            .ToArray();
        if (missingPersonIds.Length > 0)
        {
            foreach (
                var person in await PartyPeople
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(profile => missingPersonIds.Contains(profile.PartyId))
                    .ToListAsync(cancellationToken)
            )
                people[person.PartyId] = person;
        }

        var trackedOrganizationPartyIds = ChangeTracker
            .Entries<PartyOrganization>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.PartyId))
            .Select(entry => entry.Entity.PartyId)
            .ToHashSet();
        var organizations = ChangeTracker
            .Entries<PartyOrganization>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.PartyId))
            .GroupBy(entry => entry.Entity.PartyId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingOrganizationIds = affectedPartyIds
            .Where(id => !trackedOrganizationPartyIds.Contains(id))
            .ToArray();
        if (missingOrganizationIds.Length > 0)
        {
            foreach (
                var organization in await PartyOrganizations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(profile => missingOrganizationIds.Contains(profile.PartyId))
                    .ToListAsync(cancellationToken)
            )
                organizations[organization.PartyId] = organization;
        }

        var terms = new List<PartyLookupSearchTerm>();
        foreach (var partyId in affectedPartyIds)
        {
            if (
                deletedPartyIds.Contains(partyId)
                || !roots.TryGetValue(partyId, out var party)
                || party.IsDeleted
                || !party.IsActive
                || party.Type
                    is not (Domain.Enums.PartyType.Person or Domain.Enums.PartyType.Organization)
            )
                continue;

            AddSearchTerms(
                terms,
                party.Id,
                party.TenantId,
                party.Type,
                "display",
                party.DisplayName
            );
            if (
                party.Type == Domain.Enums.PartyType.Person
                && !deletedPersonPartyIds.Contains(partyId)
                && people.TryGetValue(partyId, out var person)
                && !person.IsDeleted
                && person.IsActive
                && person.TenantId == party.TenantId
            )
            {
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "full",
                    person.FullName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "given",
                    person.GivenName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "middle",
                    person.MiddleNames
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "family",
                    person.FamilyName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "first",
                    person.FirstName
                );
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "last",
                    person.LastName
                );
            }
            else if (
                party.Type == Domain.Enums.PartyType.Organization
                && !deletedOrganizationPartyIds.Contains(partyId)
                && organizations.TryGetValue(partyId, out var organization)
                && !organization.IsDeleted
                && organization.IsActive
                && organization.TenantId == party.TenantId
            )
            {
                AddSearchTerms(
                    terms,
                    party.Id,
                    party.TenantId,
                    party.Type,
                    "legal",
                    organization.LegalName
                );
            }

            terms.Add(
                new PartyLookupSearchTerm
                {
                    PartyId = party.Id,
                    TenantId = party.TenantId,
                    PartyType = party.Type,
                    FieldKey = PartyLookupSearchCandidateTerms.IndexedMarkerField,
                    ProfileVersion = PartyLookupSearchCandidateTerms.IndexVersion,
                    Term = PartyLookupSearchCandidateTerms.IndexedMarkerTerm,
                }
            );
        }

        PartyLookupSearchTerms.AddRange(terms);
    }

    private static void AddSearchTerms(
        ICollection<PartyLookupSearchTerm> destination,
        Guid partyId,
        Guid? tenantId,
        Domain.Enums.PartyType partyType,
        string fieldKey,
        string? value
    )
    {
        foreach (var profile in PartyLookupSearchCandidateTerms.BuildVersionedIndexTerms(value))
        {
            foreach (var term in profile.Terms)
            {
                destination.Add(
                    new PartyLookupSearchTerm
                    {
                        PartyId = partyId,
                        TenantId = tenantId,
                        PartyType = partyType,
                        FieldKey = fieldKey,
                        ProfileVersion = profile.Version,
                        Term = term,
                    }
                );
            }
        }
    }

    protected override void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PartyKernelDbContext).Assembly);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Existing migrations use this exact table name for all providers.
        modelBuilder.Entity<PartyLookupSearchTerm>().ToTable("PartyLookupSearchTerms");

        ApplyTenantFilters(modelBuilder);
    }
}
