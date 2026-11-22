using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyEntityLookupReaderRelationalTests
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
            var a = NewParty(tenantA, PartyType.Person, "Same display");
            var b = NewParty(tenantB, PartyType.Person, "Same display");
            var platform = NewParty(null, PartyType.Person, "Same display");
            personAId = Guid.NewGuid();
            seed.Parties.AddRange(a, b, platform);
            seed.PartyPeople.AddRange(
                NewPerson(tenantA, a.Id, personAId, "Same full name"),
                NewPerson(tenantB, b.Id, Guid.NewGuid(), "Same full name"),
                NewPerson(null, platform.Id, Guid.NewGuid(), "Same full name")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(Guid.NewGuid());
        var reader = new PartyEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenantA]);
        var visibility = PersonFields();
        var page = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Same", 1, 10),
            scope,
            visibility
        );

        Assert.Equal(1, page.TotalCount);
        Assert.Equal(personAId, Assert.Single(page.Items).Item.Id);
        Assert.Equal(tenantA, page.Items[0].TenantId);
        Assert.Null(await reader.ResolveAsync(PartyType.Person, Guid.NewGuid(), scope, visibility));
    }

    [Fact]
    public async Task Platform_wide_scope_reads_only_platform_owned_party_records()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var tenantParty = NewParty(tenant, PartyType.Organization, "Shared label");
            var platformParty = NewParty(null, PartyType.Organization, "Shared label");
            seed.Parties.AddRange(tenantParty, platformParty);
            seed.PartyOrganizations.AddRange(
                NewOrganization(tenant, tenantParty.Id, "Shared legal"),
                NewOrganization(null, platformParty.Id, "Shared legal")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(Guid.Empty);
        var page = await new PartyEntityLookupReader(context).SearchAsync(
            PartyType.Organization,
            new EntityLookupRequest("party.organization", null, 1, 10),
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
            var party = NewParty(tenant, PartyType.Organization, "Private display secret");
            seed.Parties.Add(party);
            seed.PartyOrganizations.Add(NewOrganization(tenant, party.Id, "Visible legal name"));
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new PartyEntityLookupReader(context);
        var visibility = OrganizationFields() with { DisplayName = false };
        var scope = EntityLookupScope.ForTenants([tenant]);
        var hiddenSearch = await reader.SearchAsync(
            PartyType.Organization,
            new EntityLookupRequest("party.organization", "secret", 1, 20),
            scope,
            visibility
        );
        var visibleSearch = await reader.SearchAsync(
            PartyType.Organization,
            new EntityLookupRequest("party.organization", "legal", 1, 20),
            scope,
            visibility
        );
        var resolved = await reader.ResolveAsync(
            PartyType.Organization,
            await context.PartyOrganizations.Select(org => org.Id).SingleAsync(),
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
            var valid = NewParty(tenant, PartyType.Person, "valid");
            var wrongType = NewParty(tenant, PartyType.Organization, "wrong type");
            var inactive = NewParty(tenant, PartyType.Person, "inactive");
            inactive.IsActive = false;
            var deleted = NewParty(tenant, PartyType.Person, "deleted");
            deleted.IsDeleted = true;
            var tenantMismatch = NewParty(tenant, PartyType.Person, "tenant mismatch");
            seed.Parties.AddRange(valid, wrongType, inactive, deleted, tenantMismatch);
            seed.PartyPeople.AddRange(
                NewPerson(tenant, valid.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, wrongType.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, inactive.Id, Guid.NewGuid(), "needle"),
                NewPerson(tenant, deleted.Id, Guid.NewGuid(), "needle"),
                NewPerson(Guid.NewGuid(), tenantMismatch.Id, Guid.NewGuid(), "needle")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var page = await new PartyEntityLookupReader(context).SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "needle", 1, 20),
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
            var arabic = NewParty(tenant, PartyType.Person, "مَرْيَم");
            var english = NewParty(tenant, PartyType.Person, "Alice Johnson");
            var arabicDigits = NewParty(tenant, PartyType.Person, "Mariam ١٢٣");
            var organization = NewParty(tenant, PartyType.Organization, "Northstar");
            seed.Parties.AddRange(arabic, english, arabicDigits, organization);
            seed.PartyPeople.AddRange(
                NewPerson(tenant, arabic.Id, Guid.NewGuid(), "مَرْيَم"),
                NewPerson(tenant, english.Id, Guid.NewGuid(), "Alice Johnson"),
                NewPerson(tenant, arabicDigits.Id, Guid.NewGuid(), "Mariam ١٢٣")
            );
            seed.PartyOrganizations.Add(
                NewOrganization(tenant, organization.Id, "Northstar Holdings")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new PartyEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenant]);
        var arabicResult = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "مريم", 1, 20),
            scope,
            PersonFields()
        );
        var englishResult = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "aLIC Johnson", 1, 20),
            scope,
            PersonFields()
        );
        var arabicDigitResult = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Mariam 123", 1, 20),
            scope,
            PersonFields()
        );
        var organizationResult = await reader.SearchAsync(
            PartyType.Organization,
            new EntityLookupRequest("party.organization", "Northstarr Holdings", 1, 20),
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
        var exactPartyId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var prefixPartyId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var exactProfileId = Guid.NewGuid();
        var prefixProfileId = Guid.NewGuid();
        await using var db = new LookupDatabase();
        await using (var seed = db.CreateContext(Guid.Empty))
        {
            var exactParty = NewParty(tenant, PartyType.Person, "Mariam Saleh Alias");
            exactParty.Id = exactPartyId;
            var prefixParty = NewParty(tenant, PartyType.Person, "Mariam Saleh Jr");
            prefixParty.Id = prefixPartyId;
            seed.Parties.AddRange(exactParty, prefixParty);
            seed.PartyPeople.AddRange(
                NewPerson(tenant, exactParty.Id, exactProfileId, "Mariam Saleh"),
                NewPerson(tenant, prefixParty.Id, prefixProfileId, "Mariam Saleh Jr")
            );
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var page = await new PartyEntityLookupReader(context).SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Mariam Saleh", 1, 10),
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
            var party = NewParty(tenant, PartyType.Person, "Prince");
            var person = NewPerson(tenant, party.Id, Guid.NewGuid(), "Prince");
            profileId = person.Id;
            seed.Parties.Add(party);
            seed.PartyPeople.Add(person);
            await seed.SaveChangesAsync();

            Assert.NotEmpty(
                await seed
                    .PartyLookupSearchTerms.Where(term => term.PartyId == party.Id)
                    .ToListAsync()
            );

            person.FullName = "Nolan";
            party.DisplayName = "Nolan";
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new PartyEntityLookupReader(context);
        var scope = EntityLookupScope.ForTenants([tenant]);
        var stale = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Prince", 1, 20),
            scope,
            PersonFields()
        );
        var current = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Nolan", 1, 20),
            scope,
            PersonFields()
        );

        Assert.Empty(stale.Items);
        Assert.Equal(profileId, Assert.Single(current.Items).Item.Id);
    }

    [Fact]
    public async Task Backfill_processes_bounded_batches_is_repeatable_and_marks_completed_parties()
    {
        var tenant = Guid.NewGuid();
        await using var db = new LookupDatabase();
        Guid expectedProfileId;
        await using (var seed = db.CreateContext(tenant))
        {
            var parties = Enumerable
                .Range(0, 3)
                .Select(index => NewParty(tenant, PartyType.Person, $"Legacy Person {index}"))
                .ToArray();
            var people = parties
                .Select(
                    (party, index) =>
                        NewPerson(tenant, party.Id, Guid.NewGuid(), $"Legacy Person {index}")
                )
                .ToArray();
            expectedProfileId = people[2].Id;
            seed.Parties.AddRange(parties);
            seed.PartyPeople.AddRange(people);
            await seed.SaveChangesAsync();

            seed.PartyLookupSearchTerms.RemoveRange(seed.PartyLookupSearchTerms);
            await seed.SaveChangesAsync();
        }

        await using var context = db.CreateContext(tenant);
        var reader = new PartyEntityLookupReader(context);
        Assert.Equal(2, await reader.BackfillAsync(2));
        Assert.Equal(1, await reader.BackfillAsync(2));
        Assert.Equal(0, await reader.BackfillAsync(2));

        var page = await reader.SearchAsync(
            PartyType.Person,
            new EntityLookupRequest("party.person", "Legacy Person 2", 1, 10),
            EntityLookupScope.ForTenants([tenant]),
            PersonFields()
        );
        Assert.Equal(expectedProfileId, Assert.Single(page.Items).Item.Id);
        Assert.Equal(
            3,
            await context
                .PartyLookupSearchTerms.Where(term =>
                    term.FieldKey == "__indexed" && term.ProfileVersion == 1
                )
                .Select(term => term.PartyId)
                .Distinct()
                .CountAsync()
        );
    }

    private static Party NewParty(Guid? tenantId, PartyType type, string displayName) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = type,
            DisplayName = displayName,
        };

    private static PartyPerson NewPerson(Guid? tenantId, Guid partyId, Guid id, string fullName) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            PartyId = partyId,
            FullName = fullName,
        };

    private static PartyOrganization NewOrganization(
        Guid? tenantId,
        Guid partyId,
        string legalName
    ) =>
        new()
        {
            TenantId = tenantId,
            PartyId = partyId,
            LegalName = legalName,
        };

    private static PartyLookupFieldVisibility PersonFields() =>
        new(true, true, true, true, true, true, true, false, true);

    private static PartyLookupFieldVisibility OrganizationFields() =>
        new(true, false, false, false, false, false, false, true, true);

    private sealed class LookupDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public LookupDatabase()
        {
            _connectionString =
                $"Data Source=file:party-entity-lookup-{Guid.NewGuid():N}?mode=memory&cache=shared";
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();
            using var context = CreateContext(Guid.Empty);
            context.Database.EnsureCreated();
        }

        public PartyKernelDbContext CreateContext(Guid tenantId)
        {
            var options = new DbContextOptionsBuilder<SqlitePartyKernelDbContext>()
                .UseSqlite(_connectionString)
                .Options;
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            currentUser.EffectiveTenantId.Returns(tenantId);
            return new SqlitePartyKernelDbContext(
                options,
                new DatabaseOptions { Provider = "PostgreSql" },
                currentUser
            );
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class SqlitePartyKernelDbContext(
        DbContextOptions<SqlitePartyKernelDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser currentUser
    ) : PartyKernelDbContext(options, databaseOptions, currentUser)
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
