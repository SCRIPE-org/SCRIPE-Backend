using Contacts.Domain.Entities;
using Contacts.Infrastructure.Persistence.Entities;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// /// Contacts module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class ContactsDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public ContactsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Contacts";

    /// <summary>
    /// Dedicated schema for the Contacts module (default: "contacts").
    /// </summary>
    protected override string? Schema => base.Schema ?? "contacts";

    // DbSets will be added here as entities are created
    // public DbSet<{Entity}> {Entities} => Set<{Entity}>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<ContactTenantUsage> ContactTenantUsages => Set<ContactTenantUsage>();
    public DbSet<PersonProfileCreateReceipt> PersonProfileCreateReceipts =>
        Set<PersonProfileCreateReceipt>();
    public DbSet<OrganizationProfileCreateReceipt> OrganizationProfileCreateReceipts =>
        Set<OrganizationProfileCreateReceipt>();
    public DbSet<ContactPointCreateReceipt> ContactPointCreateReceipts =>
        Set<ContactPointCreateReceipt>();
    public DbSet<PersonProfile> PersonProfiles => Set<PersonProfile>();
    public DbSet<OrganizationProfile> OrganizationProfiles => Set<OrganizationProfile>();
    public DbSet<ContactRole> ContactRoles => Set<ContactRole>();
    public DbSet<ContactPoint> ContactPoints => Set<ContactPoint>();
    public DbSet<ContactRelationship> ContactRelationships => Set<ContactRelationship>();
    public DbSet<ContactMergeCandidate> MergeCandidates => Set<ContactMergeCandidate>();
    public DbSet<ContactLookupSearchTerm> ContactLookupSearchTerms =>
        Set<ContactLookupSearchTerm>();

    /// <summary>
    /// Index one bounded batch of existing active typed Contacts without changing their canonical
    /// rows or audit timestamps. The marker is written in the same database save as the terms.
    /// </summary>
    public async Task<int> BackfillPartyLookupSearchTermsAsync(
        int batchSize,
        CancellationToken cancellationToken = default
    )
    {
        if (batchSize is < 1 or > 500)
            return 0;

        var roots = await Contacts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(party =>
                !party.IsDeleted
                && party.IsActive
                && (
                    party.Type == Domain.Enums.ContactType.Person
                        && PersonProfiles
                            .IgnoreQueryFilters()
                            .Any(person =>
                                person.ContactId == party.Id
                                && !person.IsDeleted
                                && person.IsActive
                                && person.TenantId == party.TenantId
                            )
                    || party.Type == Domain.Enums.ContactType.Organization
                        && OrganizationProfiles
                            .IgnoreQueryFilters()
                            .Any(organization =>
                                organization.ContactId == party.Id
                                && !organization.IsDeleted
                                && organization.IsActive
                                && organization.TenantId == party.TenantId
                            )
                )
                && !ContactLookupSearchTerms
                    .IgnoreQueryFilters()
                    .Any(term =>
                        term.ContactId == party.Id
                        && term.FieldKey == ContactLookupSearchCandidateTerms.IndexedMarkerField
                        && term.ProfileVersion == ContactLookupSearchCandidateTerms.IndexVersion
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
                Person = party.Type == Domain.Enums.ContactType.Person
                    ? PersonProfiles
                        .IgnoreQueryFilters()
                        .Where(person =>
                            person.ContactId == party.Id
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
                Organization = party.Type == Domain.Enums.ContactType.Organization
                    ? OrganizationProfiles
                        .IgnoreQueryFilters()
                        .Where(organization =>
                            organization.ContactId == party.Id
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

        var terms = new List<ContactLookupSearchTerm>();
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
                new ContactLookupSearchTerm
                {
                    ContactId = party.Id,
                    TenantId = party.TenantId,
                    ContactType = party.Type,
                    FieldKey = ContactLookupSearchCandidateTerms.IndexedMarkerField,
                    ProfileVersion = ContactLookupSearchCandidateTerms.IndexVersion,
                    Term = ContactLookupSearchCandidateTerms.IndexedMarkerTerm,
                }
            );
        }

        await ContactLookupSearchTerms.AddRangeAsync(terms, cancellationToken);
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
            .Entries<Contact>()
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
            .Entries<PersonProfile>()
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
            .Entries<OrganizationProfile>()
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
            .Concat(personEntries.Select(entry => entry.Entity.ContactId))
            .Concat(organizationEntries.Select(entry => entry.Entity.ContactId))
            .Distinct()
            .ToArray();
        if (affectedPartyIds.Length == 0)
            return;

        foreach (
            var trackedTerm in ChangeTracker
                .Entries<ContactLookupSearchTerm>()
                .Where(entry => affectedPartyIds.Contains(entry.Entity.ContactId))
                .ToArray()
        )
        {
            trackedTerm.State = EntityState.Detached;
        }

        var existingTerms = await ContactLookupSearchTerms
            .IgnoreQueryFilters()
            .Where(term => affectedPartyIds.Contains(term.ContactId))
            .ToListAsync(cancellationToken);
        ContactLookupSearchTerms.RemoveRange(existingTerms);

        var deletedPartyIds = partyEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var deletedPersonPartyIds = personEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var deletedOrganizationPartyIds = organizationEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();

        var trackedPartyIds = ChangeTracker
            .Entries<Contact>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.Id))
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var roots = ChangeTracker
            .Entries<Contact>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.Id))
            .ToDictionary(entry => entry.Entity.Id, entry => entry.Entity);
        var missingRootIds = affectedPartyIds.Where(id => !trackedPartyIds.Contains(id)).ToArray();
        if (missingRootIds.Length > 0)
        {
            foreach (
                var root in await Contacts
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(party => missingRootIds.Contains(party.Id))
                    .ToListAsync(cancellationToken)
            )
                roots[root.Id] = root;
        }

        var trackedPersonPartyIds = ChangeTracker
            .Entries<PersonProfile>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.ContactId))
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var people = ChangeTracker
            .Entries<PersonProfile>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.ContactId))
            .GroupBy(entry => entry.Entity.ContactId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingPersonIds = affectedPartyIds
            .Where(id => !trackedPersonPartyIds.Contains(id))
            .ToArray();
        if (missingPersonIds.Length > 0)
        {
            foreach (
                var person in await PersonProfiles
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(profile => missingPersonIds.Contains(profile.ContactId))
                    .ToListAsync(cancellationToken)
            )
                people[person.ContactId] = person;
        }

        var trackedOrganizationPartyIds = ChangeTracker
            .Entries<OrganizationProfile>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.ContactId))
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var organizations = ChangeTracker
            .Entries<OrganizationProfile>()
            .Where(entry => affectedPartyIds.Contains(entry.Entity.ContactId))
            .GroupBy(entry => entry.Entity.ContactId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingOrganizationIds = affectedPartyIds
            .Where(id => !trackedOrganizationPartyIds.Contains(id))
            .ToArray();
        if (missingOrganizationIds.Length > 0)
        {
            foreach (
                var organization in await OrganizationProfiles
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(profile => missingOrganizationIds.Contains(profile.ContactId))
                    .ToListAsync(cancellationToken)
            )
                organizations[organization.ContactId] = organization;
        }

        var terms = new List<ContactLookupSearchTerm>();
        foreach (var contactId in affectedPartyIds)
        {
            if (
                deletedPartyIds.Contains(contactId)
                || !roots.TryGetValue(contactId, out var party)
                || party.IsDeleted
                || !party.IsActive
                || party.Type
                    is not (
                        Domain.Enums.ContactType.Person
                        or Domain.Enums.ContactType.Organization
                    )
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
                party.Type == Domain.Enums.ContactType.Person
                && !deletedPersonPartyIds.Contains(contactId)
                && people.TryGetValue(contactId, out var person)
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
                party.Type == Domain.Enums.ContactType.Organization
                && !deletedOrganizationPartyIds.Contains(contactId)
                && organizations.TryGetValue(contactId, out var organization)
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
                new ContactLookupSearchTerm
                {
                    ContactId = party.Id,
                    TenantId = party.TenantId,
                    ContactType = party.Type,
                    FieldKey = ContactLookupSearchCandidateTerms.IndexedMarkerField,
                    ProfileVersion = ContactLookupSearchCandidateTerms.IndexVersion,
                    Term = ContactLookupSearchCandidateTerms.IndexedMarkerTerm,
                }
            );
        }

        ContactLookupSearchTerms.AddRange(terms);
    }

    private static void AddSearchTerms(
        ICollection<ContactLookupSearchTerm> destination,
        Guid contactId,
        Guid? tenantId,
        Domain.Enums.ContactType contactType,
        string fieldKey,
        string? value
    )
    {
        foreach (var profile in ContactLookupSearchCandidateTerms.BuildVersionedIndexTerms(value))
        {
            foreach (var term in profile.Terms)
            {
                destination.Add(
                    new ContactLookupSearchTerm
                    {
                        ContactId = contactId,
                        TenantId = tenantId,
                        ContactType = contactType,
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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContactsDbContext).Assembly);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }
}
