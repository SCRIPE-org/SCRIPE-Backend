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
    public async Task<int> BackfillContactLookupSearchTermsAsync(
        int batchSize,
        CancellationToken cancellationToken = default
    )
    {
        if (batchSize is < 1 or > 500)
            return 0;

        var roots = await Contacts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(contact =>
                !contact.IsDeleted
                && contact.IsActive
                && (
                    contact.Type == Domain.Enums.ContactType.Person
                        && PersonProfiles
                            .IgnoreQueryFilters()
                            .Any(person =>
                                person.ContactId == contact.Id
                                && !person.IsDeleted
                                && person.IsActive
                                && person.TenantId == contact.TenantId
                            )
                    || contact.Type == Domain.Enums.ContactType.Organization
                        && OrganizationProfiles
                            .IgnoreQueryFilters()
                            .Any(organization =>
                                organization.ContactId == contact.Id
                                && !organization.IsDeleted
                                && organization.IsActive
                                && organization.TenantId == contact.TenantId
                            )
                )
                && !ContactLookupSearchTerms
                    .IgnoreQueryFilters()
                    .Any(term =>
                        term.ContactId == contact.Id
                        && term.FieldKey == ContactLookupSearchCandidateTerms.IndexedMarkerField
                        && term.ProfileVersion == ContactLookupSearchCandidateTerms.IndexVersion
                    )
            )
            .OrderBy(contact => contact.Id)
            .Take(batchSize)
            .Select(contact => new
            {
                contact.Id,
                contact.TenantId,
                contact.Type,
                contact.DisplayName,
                Person = contact.Type == Domain.Enums.ContactType.Person
                    ? PersonProfiles
                        .IgnoreQueryFilters()
                        .Where(person =>
                            person.ContactId == contact.Id
                            && !person.IsDeleted
                            && person.IsActive
                            && person.TenantId == contact.TenantId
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
                Organization = contact.Type == Domain.Enums.ContactType.Organization
                    ? OrganizationProfiles
                        .IgnoreQueryFilters()
                        .Where(organization =>
                            organization.ContactId == contact.Id
                            && !organization.IsDeleted
                            && organization.IsActive
                            && organization.TenantId == contact.TenantId
                        )
                        .Select(organization => new { organization.LegalName })
                        .FirstOrDefault()
                    : null,
            })
            .ToListAsync(cancellationToken);

        if (roots.Count == 0)
            return 0;

        var terms = new List<ContactLookupSearchTerm>();
        foreach (var contact in roots)
        {
            AddSearchTerms(
                terms,
                contact.Id,
                contact.TenantId,
                contact.Type,
                "display",
                contact.DisplayName
            );
            if (contact.Person is not null)
            {
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "full",
                    contact.Person.FullName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "given",
                    contact.Person.GivenName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "middle",
                    contact.Person.MiddleNames
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "family",
                    contact.Person.FamilyName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "first",
                    contact.Person.FirstName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "last",
                    contact.Person.LastName
                );
            }
            else if (contact.Organization is not null)
            {
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "legal",
                    contact.Organization.LegalName
                );
            }

            terms.Add(
                new ContactLookupSearchTerm
                {
                    ContactId = contact.Id,
                    TenantId = contact.TenantId,
                    ContactType = contact.Type,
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
        await SynchronizeContactLookupSearchTermsAsync(cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges()
    {
        return SaveChanges(true);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SynchronizeContactLookupSearchTermsAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private async Task SynchronizeContactLookupSearchTermsAsync(CancellationToken cancellationToken)
    {
        ChangeTracker.DetectChanges();
        var contactEntries = ChangeTracker
            .Entries<Contact>()
            .Where(entry =>
                entry.State == EntityState.Added
                || entry.State == EntityState.Deleted
                || (
                    entry.State == EntityState.Modified
                    && (
                        entry.Property(contact => contact.DisplayName).IsModified
                        || entry.Property(contact => contact.Type).IsModified
                        || entry.Property(contact => contact.TenantId).IsModified
                        || entry.Property(contact => contact.IsDeleted).IsModified
                        || entry.Property(contact => contact.IsActive).IsModified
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

        var affectedContactIds = contactEntries
            .Select(entry => entry.Entity.Id)
            .Concat(personEntries.Select(entry => entry.Entity.ContactId))
            .Concat(organizationEntries.Select(entry => entry.Entity.ContactId))
            .Distinct()
            .ToArray();
        if (affectedContactIds.Length == 0)
            return;

        foreach (
            var trackedTerm in ChangeTracker
                .Entries<ContactLookupSearchTerm>()
                .Where(entry => affectedContactIds.Contains(entry.Entity.ContactId))
                .ToArray()
        )
        {
            trackedTerm.State = EntityState.Detached;
        }

        var existingTerms = await ContactLookupSearchTerms
            .IgnoreQueryFilters()
            .Where(term => affectedContactIds.Contains(term.ContactId))
            .ToListAsync(cancellationToken);
        ContactLookupSearchTerms.RemoveRange(existingTerms);

        var deletedContactIds = contactEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var deletedPersonContactIds = personEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var deletedOrganizationContactIds = organizationEntries
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();

        var trackedContactIds = ChangeTracker
            .Entries<Contact>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.Id))
            .Select(entry => entry.Entity.Id)
            .ToHashSet();
        var roots = ChangeTracker
            .Entries<Contact>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.Id))
            .ToDictionary(entry => entry.Entity.Id, entry => entry.Entity);
        var missingRootIds = affectedContactIds.Where(id => !trackedContactIds.Contains(id)).ToArray();
        if (missingRootIds.Length > 0)
        {
            foreach (
                var root in await Contacts
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(contact => missingRootIds.Contains(contact.Id))
                    .ToListAsync(cancellationToken)
            )
                roots[root.Id] = root;
        }

        var trackedPersonContactIds = ChangeTracker
            .Entries<PersonProfile>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.ContactId))
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var people = ChangeTracker
            .Entries<PersonProfile>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.ContactId))
            .GroupBy(entry => entry.Entity.ContactId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingPersonIds = affectedContactIds
            .Where(id => !trackedPersonContactIds.Contains(id))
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

        var trackedOrganizationContactIds = ChangeTracker
            .Entries<OrganizationProfile>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.ContactId))
            .Select(entry => entry.Entity.ContactId)
            .ToHashSet();
        var organizations = ChangeTracker
            .Entries<OrganizationProfile>()
            .Where(entry => affectedContactIds.Contains(entry.Entity.ContactId))
            .GroupBy(entry => entry.Entity.ContactId)
            .ToDictionary(group => group.Key, group => group.First().Entity);
        var missingOrganizationIds = affectedContactIds
            .Where(id => !trackedOrganizationContactIds.Contains(id))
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
        foreach (var contactId in affectedContactIds)
        {
            if (
                deletedContactIds.Contains(contactId)
                || !roots.TryGetValue(contactId, out var contact)
                || contact.IsDeleted
                || !contact.IsActive
                || contact.Type
                    is not (
                        Domain.Enums.ContactType.Person
                        or Domain.Enums.ContactType.Organization
                    )
            )
                continue;

            AddSearchTerms(
                terms,
                contact.Id,
                contact.TenantId,
                contact.Type,
                "display",
                contact.DisplayName
            );
            if (
                contact.Type == Domain.Enums.ContactType.Person
                && !deletedPersonContactIds.Contains(contactId)
                && people.TryGetValue(contactId, out var person)
                && !person.IsDeleted
                && person.IsActive
                && person.TenantId == contact.TenantId
            )
            {
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "full",
                    person.FullName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "given",
                    person.GivenName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "middle",
                    person.MiddleNames
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "family",
                    person.FamilyName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "first",
                    person.FirstName
                );
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "last",
                    person.LastName
                );
            }
            else if (
                contact.Type == Domain.Enums.ContactType.Organization
                && !deletedOrganizationContactIds.Contains(contactId)
                && organizations.TryGetValue(contactId, out var organization)
                && !organization.IsDeleted
                && organization.IsActive
                && organization.TenantId == contact.TenantId
            )
            {
                AddSearchTerms(
                    terms,
                    contact.Id,
                    contact.TenantId,
                    contact.Type,
                    "legal",
                    organization.LegalName
                );
            }

            terms.Add(
                new ContactLookupSearchTerm
                {
                    ContactId = contact.Id,
                    TenantId = contact.TenantId,
                    ContactType = contact.Type,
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
