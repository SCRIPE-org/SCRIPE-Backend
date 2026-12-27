using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

public sealed class ContactEntityLookupReaderRelationalTests
{
    [Fact]
    public async Task Search_applies_exact_multi_tenant_scope_before_count_and_page_and_never_returns_profile_ids_cross_tenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await using var db = new LookupDatabase();
        Guid personAId;
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var a = NewContact(tenantA, ContactType.Person, "Same display");
            var b = NewContact(tenantB, ContactType.Person, "Same display");
            var platform = NewContact(null, ContactType.Person, "Same display");
            personAId = Guid.NewGuid();
            seed.Contacts.AddRange(a, b, platform);
            seed.PersonProfiles.AddRange(
                NewPerson(tenantA, a.Id, personAId, "Same full name"),
                NewPerson(tenantB, b.Id, Guid.NewGuid(), "Same full name"),
                NewPerson(null, platform.Id, Guid.NewGuid(), "Same full name")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(Guid.NewGuid());
        var reader = new ContactEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenantA]);
        var visibility = PersonFields();
        var page = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Same", 1, 10),
            scope,
            visibility
        );

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(personAId, Assert.Single(page.Items).Item.Id);
        Assert.Equal(tenantA, page.Items[0].TenantId);
        Assert.Null(
            await reader.ResolveAsync(ContactType.Person, Guid.NewGuid(), scope, visibility)
        );
    }

    [Fact]
    public async Task Platform_wide_scope_reads_only_platform_owned_contact_records()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var tenantContact = NewContact(tenant, ContactType.Organization, "Shared label");
            var platformContact = NewContact(null, ContactType.Organization, "Shared label");
            seed.Contacts.AddRange(tenantContact, platformContact);
            seed.OrganizationProfiles.AddRange(
                NewOrganization(tenant, tenantContact.Id, "Shared legal"),
                NewOrganization(null, platformContact.Id, "Shared legal")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(Guid.Empty);
        var page = await new ContactEntityLookupReader(context).SearchAsync(
            ContactType.Organization,
            new EntityLookupRequest("contacts.organization", null, 1, 10),
            EntityLookupScope.PlatformWide,
            OrganizationFields()
        );

        Assert.Equal(1, page.TotalCount);
        Assert.Null(Assert.Single(page.Items).TenantId);
    }

    [Fact]
    public async Task Hidden_name_does_not_match_or_affect_count_and_visible_legal_name_is_the_only_label()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var contact = NewContact(tenant, ContactType.Organization, "Private display secret");
            seed.Contacts.Add(contact);
            seed.OrganizationProfiles.Add(NewOrganization(tenant, contact.Id, "Visible legal name"));
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new ContactEntityLookupReader(context);
        var visibility = OrganizationFields() with { DisplayName = false };
        var scope = EntityLookupScope.ForTenants([tenant]);
        var hiddenSearch = await reader.SearchAsync(
            ContactType.Organization,
            new EntityLookupRequest("contacts.organization", "secret", 1, 20),
            scope,
            visibility
        );
        var visibleSearch = await reader.SearchAsync(
            ContactType.Organization,
            new EntityLookupRequest("contacts.organization", "legal", 1, 20),
            scope,
            visibility
        );
        var resolved = await reader.ResolveAsync(
            ContactType.Organization,
            await context.OrganizationProfiles.Select(org => org.Id).SingleAsync(),
            scope,
            visibility
        );

        Assert.Equal(0, hiddenSearch.TotalCount);
        Assert.Equal("Visible legal name", Assert.Single(visibleSearch.Items).Item.DisplayName);
        Assert.Equal("Visible legal name", resolved!.Item.DisplayName);
    }

    [Fact]
    public async Task Reader_excludes_inactive_deleted_tenant_mismatched_and_type_mismatched_rows()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var valid = NewContact(tenant, ContactType.Person, "valid");
            var wrongType = NewContact(tenant, ContactType.Organization, "wrong type");
            var inactive = NewContact(tenant, ContactType.Person, "inactive");
            inactive.IsActive = false;
            var deleted = NewContact(tenant, ContactType.Person, "deleted");
            deleted.IsDeleted = true;
            var tenantMismatch = NewContact(tenant, ContactType.Person, "tenant mismatch");
            seed.Contacts.AddRange(valid, wrongType, inactive, deleted, tenantMismatch);
            seed.PersonProfiles.AddRange(
                NewPerson(tenant, valid.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, wrongType.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, inactive.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, deleted.Id, Guid.NewGuid(), "needle"),
                NewPerson(Guid.NewGuid(), tenantMismatch.Id, Guid.NewGuid(), "needle")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var page = await new ContactEntityLookupReader(context).SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "needle", 1, 20),
            EntityLookupScope.ForTenants([tenant]),
            PersonFields()
        );

        Assert.Equal(1, page.TotalCount);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Shared_search_normalizes_arabic_harakat_and_ranks_bounded_english_typo_candidates()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var arabic = NewContact(tenant, ContactType.Person, "مَرْيَم");
            var english = NewContact(tenant, ContactType.Person, "Alice Johnson");
            var arabicDigits = NewContact(tenant, ContactType.Person, "Mariam ١٢٣");
            var organization = NewContact(tenant, ContactType.Organization, "Northstar");
            seed.Contacts.AddRange(arabic, english, arabicDigits, organization);
            seed.PersonProfiles.AddRange(
                NewPerson(tenant, arabic.Id, Guid.NewGuid(), "مَرْيَم"),
                NewPerson(tenant, english.Id, Guid.NewGuid(), "Alice Johnson"),
                NewPerson(tenant, arabicDigits.Id, Guid.NewGuid(), "Mariam ١٢٣")
            );
            seed.OrganizationProfiles.Add(
                NewOrganization(tenant, organization.Id, "Northstar Holdings")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new ContactEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenant]);
        var arabicResult = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "مريم", 1, 20),
            scope,
            PersonFields()
        );
        var englishResult = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "aLIC Johnson", 1, 20),
            scope,
            PersonFields()
        );
        var arabicDigitResult = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Mariam 123", 1, 20),
            scope,
            PersonFields()
        );
        var organizationResult = await reader.SearchAsync(
            ContactType.Organization,
            new EntityLookupRequest("contacts.organization", "Northstarr Holdings", 1, 20),
            scope,
            OrganizationFields()
        );

        Assert.Equal("مَرْيَم", Assert.Single(arabicResult.Items).Item.DisplayName);
        Assert.Equal("Alice Johnson", Assert.Single(englishResult.Items).Item.DisplayName);
        Assert.Equal("Mariam ١٢٣", Assert.Single(arabicDigitResult.Items).Item.DisplayName);
        Assert.Equal("Northstar", Assert.Single(organizationResult.Items).Item.DisplayName);
    }

    [Fact]
    public async Task Search_ranks_best_visible_alias_match_instead_of_first_matching_name_field()
    {
        var tenant = Guid.NewGuid();
        var exactContactId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var prefixContactId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var exactProfileId = Guid.NewGuid();
        var prefixProfileId = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var exactContact = NewContact(tenant, ContactType.Person, "Mariam Saleh Alias");
            exactContact.Id = exactContactId;
            var prefixContact = NewContact(tenant, ContactType.Person, "Mariam Saleh Jr");
            prefixContact.Id = prefixContactId;
            seed.Contacts.AddRange(exactContact, prefixContact);
            seed.PersonProfiles.AddRange(
                NewPerson(tenant, exactContact.Id, exactProfileId, "Mariam Saleh"),
                NewPerson(tenant, prefixContact.Id, prefixProfileId, "Mariam Saleh Jr")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var page = await new ContactEntityLookupReader(context).SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Mariam Saleh", 1, 10),
            EntityLookupScope.ForTenants([tenant]),
            PersonFields()
        );

        Assert.Equal(2, page.Items.Count);
        Assert.Equal(exactProfileId, page.Items[0].Item.Id);
        Assert.Equal(prefixProfileId, page.Items[1].Item.Id);
    }

    [Fact]
    public async Task Name_index_is_synchronized_in_the_same_save_and_stale_terms_stop_matching_after_update()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        Guid profileId;
        await using (var seed = db.CreateContext(tenant))
        {
            var contact = NewContact(tenant, ContactType.Person, "Prince");
            var person = NewPerson(tenant, contact.Id, Guid.NewGuid(), "Prince");
            profileId = person.Id;
            seed.Contacts.Add(contact);
            seed.PersonProfiles.Add(person);
            await seed.SaveChangesAsync();

            Assert.NotEmpty(
                await seed
                    .ContactLookupSearchTerms.Where(term => term.ContactId == contact.Id)
                    .ToListAsync()
            );

            person.FullName = "Nolan";
            contact.DisplayName = "Nolan";
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new ContactEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenant]);
        var stale = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Prince", 1, 20),
            scope,
            PersonFields()
        );
        var current = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Nolan", 1, 20),
            scope,
            PersonFields()
        );

        Assert.Empty(stale.Items);
        Assert.Equal(profileId, Assert.Single(current.Items).Item.Id);
    }

    [Fact]
    public async Task Backfill_processes_bounded_batches_is_repeatable_and_marks_completed_contacts()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        Guid expectedProfileId;
        await using (var seed = db.CreateContext(tenant))
        {
            var contacts = Enumerable
                .Range(0, 3)
                .Select(index => NewContact(tenant, ContactType.Person, $"Legacy Person {index}"))
                .ToArray();
            var people = contacts
                .Select(
                    (contact, index) =>
                        NewPerson(tenant, contact.Id, Guid.NewGuid(), $"Legacy Person {index}")
                )
                .ToArray();
            expectedProfileId = people[2].Id;
            seed.Contacts.AddRange(contacts);
            seed.PersonProfiles.AddRange(people);
            await seed.SaveChangesAsync();

            seed.ContactLookupSearchTerms.RemoveRange(seed.ContactLookupSearchTerms);
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new ContactEntityLookupReader(context);
        Assert.Equal(2, await reader.BackfillAsync(2));
        Assert.Equal(1, await reader.BackfillAsync(2));
        Assert.Equal(0, await reader.BackfillAsync(2));

        var page = await reader.SearchAsync(
            ContactType.Person,
            new EntityLookupRequest("contacts.person", "Legacy Person 2", 1, 10),
            EntityLookupScope.ForTenants([tenant]),
            PersonFields()
        );
        Assert.Equal(expectedProfileId, Assert.Single(page.Items).Item.Id);
        Assert.Equal(
            3,
            await context
                .ContactLookupSearchTerms.Where(term =>
                    term.FieldKey == "__indexed" && term.ProfileVersion == 1
                )
                .Select(term => term.ContactId)
                .Distinct()
                .CountAsync()
        );
    }

    private static Contact NewContact(Guid? tenantId, ContactType type, string displayName) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = type,
            DisplayName = displayName,
        };

    private static PersonProfile NewPerson(
        Guid? tenantId,
        Guid contactId,
        Guid id,
        string fullName
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            ContactId = contactId,
            FullName = fullName,
        };

    private static OrganizationProfile NewOrganization(
        Guid? tenantId,
        Guid contactId,
        string legalName
    ) =>
        new()
        {
            TenantId = tenantId,
            ContactId = contactId,
            LegalName = legalName,
        };

    private static ContactLookupFieldVisibility PersonFields() =>
        new(true, true, true, true, true, true, true, false, true);

    private static ContactLookupFieldVisibility OrganizationFields() =>
        new(true, false, false, false, false, false, false, true, true);

    private sealed class LookupDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public LookupDatabase()
        {
            _connectionString =
                $"Data Source=file:contact-entity-lookup-{Guid.NewGuid():N}?mode=memory&cache=shared";
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();
            using var context = CreateContext(Guid.Empty);
            context.Database.EnsureCreated();
        }

        public ContactsDbContext CreateContext(Guid tenantId)
        {
            var options = new DbContextOptionsBuilder<SqliteContactsDbContext>()
                .UseSqlite(_connectionString)
                .Options;
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            currentUser.EffectiveTenantId.Returns(tenantId);
            return new SqliteContactsDbContext(
                options,
                new DatabaseOptions { Provider = "PostgreSql" },
                currentUser
            );
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class SqliteContactsDbContext(
        DbContextOptions<SqliteContactsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser currentUser
    ) : ContactsDbContext(options, databaseOptions, currentUser)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var rowVersion = entityType.FindProperty("RowVersion");
                if (rowVersion is not null && rowVersion.ClrType == typeof(byte[]))
                {
                    rowVersion.ValueGenerated = Microsoft
                        .EntityFrameworkCore
                        .Metadata
                        .ValueGenerated
                        .Never;
                    rowVersion.SetDefaultValue(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });
                }
            }
        }
    }
}
