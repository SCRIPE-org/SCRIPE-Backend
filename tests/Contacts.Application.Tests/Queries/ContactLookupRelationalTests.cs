using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;

namespace Contacts.Application.Tests.Queries;

public sealed class PartyContactLookupRelationalTests
{
    [Theory]
    [InlineData(ContactType.Person)]
    [InlineData(ContactType.Organization)]
    public async Task Reader_returns_only_active_type_coherent_same_tenant_party_profiles(
        ContactType type
    )
    {
        var tenant = Guid.NewGuid();
        var foreignTenant = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();

        await using (var seed = database.CreateContext(Guid.Empty))
        {
            var matching = Contact(tenant, type, type == ContactType.Person ? "أحمد" : "Northstar");
            var foreign = Contact(foreignTenant, type, "Foreign");
            var mismatchedTenant = Contact(tenant, type, "Wrong profile tenant");
            var mismatchedType = Contact(
                tenant,
                type == ContactType.Person ? ContactType.Organization : ContactType.Person,
                "Wrong type"
            );
            var orphan = Contact(tenant, type, "Missing profile");
            var deleted = Contact(tenant, type, "Deleted");
            deleted.IsDeleted = true;
            var inactiveRoot = Contact(tenant, type, "Inactive root");
            inactiveRoot.IsActive = false;
            var inactiveProfile = Contact(tenant, type, "Inactive profile");
            seed.Contacts.AddRange(
                matching,
                foreign,
                mismatchedTenant,
                mismatchedType,
                orphan,
                deleted,
                inactiveRoot,
                inactiveProfile
            );

            if (type == ContactType.Person)
            {
                seed.PersonProfiles.AddRange(
                    Person(tenant, matching.Id, "أحمد"),
                    Person(foreignTenant, foreign.Id, "Foreign"),
                    Person(foreignTenant, mismatchedTenant.Id, "Wrong profile tenant"),
                    Person(tenant, mismatchedType.Id, "Wrong type"),
                    Person(tenant, deleted.Id, "Deleted"),
                    Person(tenant, inactiveRoot.Id, "Inactive root"),
                    Person(tenant, inactiveProfile.Id, "Inactive profile", isActive: false)
                );
            }
            else
            {
                seed.OrganizationProfiles.AddRange(
                    Organization(tenant, matching.Id, "Northstar LLC"),
                    Organization(foreignTenant, foreign.Id, "Foreign LLC"),
                    Organization(foreignTenant, mismatchedTenant.Id, "Wrong profile tenant LLC"),
                    Organization(tenant, mismatchedType.Id, "Wrong type LLC"),
                    Organization(tenant, deleted.Id, "Deleted LLC"),
                    Organization(tenant, inactiveRoot.Id, "Inactive root LLC"),
                    Organization(
                        tenant,
                        inactiveProfile.Id,
                        "Inactive profile LLC",
                        isActive: false
                    )
                );
            }

            await seed.SaveChangesAsync();
        }

        await using var context = database.CreateContext(tenant);
        var page = await new PartyContactLookupReader(
            context,
            new PartyEntityLookupReader(context)
        ).SearchAsync(tenant, type, 1, 20, null);

        Assert.Equal(1, page.TotalCount);
        var result = Assert.Single(page.Items);
        Assert.Equal(type, result.Type);
        Assert.Equal(type == ContactType.Person ? "أحمد" : "Northstar", result.DisplayName);
        Assert.Equal(
            tenant,
            await context
                .Contacts.Where(p => p.Id == result.ContactId)
                .Select(p => p.TenantId)
                .SingleAsync()
        );

        if (type == ContactType.Organization)
        {
            var genericLookup = await new PartyOrganizationRepository(context).GetLookupPagedAsync(
                1,
                20,
                null
            );
            Assert.Equal(1, genericLookup.TotalCount);
            Assert.Equal("Northstar LLC", Assert.Single(genericLookup.Items).LegalName);
        }
    }

    [Fact]
    public async Task Person_search_roundtrips_unicode_one_token_and_paginates_with_canonical_ids()
    {
        var tenant = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();
        await using (var seed = database.CreateContext(tenant))
        {
            foreach (var name in new[] { "مَرْيَم", "Élodie", "Prince" })
            {
                var party = Contact(tenant, ContactType.Person, name);
                seed.Contacts.Add(party);
                seed.PersonProfiles.Add(Person(tenant, party.Id, name));
            }

            await seed.SaveChangesAsync();
        }

        await using var context = database.CreateContext(tenant);
        var reader = new PartyContactLookupReader(context, new PartyEntityLookupReader(context));
        foreach (
            var (name, query) in new[]
            {
                ("مَرْيَم", "مريم"),
                ("Élodie", "élodie"),
                ("Prince", "Prince"),
            }
        )
        {
            var expectedPartyId = await context
                .Contacts.Where(party => party.TenantId == tenant && party.DisplayName == name)
                .Select(party => party.Id)
                .SingleAsync();
            var page = await reader.SearchAsync(tenant, ContactType.Person, 1, 1, query);
            Assert.Equal(1, page.TotalCount);
            var selected = Assert.Single(page.Items);
            Assert.Equal(name, selected.FullName);
            Assert.Equal(expectedPartyId, selected.ContactId);
        }

        var typoMatch = await reader.SearchAsync(tenant, ContactType.Person, 1, 20, "Prnce");
        Assert.Equal(1, typoMatch.TotalCount);
        Assert.Equal("Prince", Assert.Single(typoMatch.Items).FullName);

        var paged = await reader.SearchAsync(tenant, ContactType.Person, 1, 2, null);
        Assert.Equal(3, paged.TotalCount);
        Assert.Equal(2, paged.Items.Count);
        Assert.All(paged.Items, item => Assert.NotEqual(Guid.Empty, item.ContactId));
    }

    [Fact]
    public async Task Handler_requires_tenant_and_encrypts_canonical_party_id()
    {
        var tenant = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var reader = Substitute.For<IPartyContactLookupReader>();
        var currentUser = Substitute.For<ICurrentUser>();
        var encryptor = Substitute.For<IIdEncryptionService>();
        currentUser.TenantId.Returns(tenant);
        reader
            .SearchAsync(tenant, ContactType.Person, 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(
                new PagedResult<PartyContactLookupRecord>(
                    [new(contactId, ContactType.Person, "مريم", "مريم", null, DateTime.UtcNow)],
                    1,
                    1,
                    20,
                    mayHaveMoreResults: true
                )
            );
        encryptor.Encrypt(contactId).Returns("opaque-party-id");

        var handler = new GetPartyContactLookupQueryHandler(
            reader,
            currentUser,
            encryptor,
            EmptyRestrictions()
        );
        var result = await handler.Handle(new(ContactType.Person), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("opaque-party-id", Assert.Single(result.Value.Items).Id);
        Assert.True(result.Value.MayHaveMoreResults);
        await reader
            .Received(1)
            .SearchAsync(tenant, ContactType.Person, 1, 20, null, Arg.Any<CancellationToken>());

        currentUser.TenantId.Returns((Guid?)null);
        var denied = await handler.Handle(new(ContactType.Person), default);
        Assert.False(denied.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, denied.Error.Code);
        await reader
            .Received(1)
            .SearchAsync(
                Arg.Any<Guid>(),
                Arg.Any<ContactType>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(ContactType.Person, "FullName", "person-profiles")]
    [InlineData(ContactType.Organization, "LegalName", "organization-profiles")]
    [InlineData(ContactType.Person, "DisplayName", "contacts")]
    public async Task Handler_fails_closed_before_search_when_a_match_or_label_field_is_restricted(
        ContactType type,
        string restrictedField,
        string resource
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var reader = Substitute.For<IPartyContactLookupReader>();
        var restrictions = EmptyRestrictions();
        restrictions
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>([restrictedField], StringComparer.OrdinalIgnoreCase)
                )
            );
        var handler = new GetPartyContactLookupQueryHandler(
            reader,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            restrictions
        );

        var result = await handler.Handle(new(type, Search: "private"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await reader
            .DidNotReceive()
            .SearchAsync(
                Arg.Any<Guid>(),
                Arg.Any<ContactType>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handler_rejects_offset_overflow_before_querying()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var reader = Substitute.For<IPartyContactLookupReader>();
        var handler = new GetPartyContactLookupQueryHandler(
            reader,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            EmptyRestrictions()
        );

        var result = await handler.Handle(new(ContactType.Person, int.MaxValue, 100), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        await reader
            .DidNotReceive()
            .SearchAsync(
                Arg.Any<Guid>(),
                Arg.Any<ContactType>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static Contact Contact(Guid tenant, ContactType type, string name) =>
        new()
        {
            TenantId = tenant,
            Type = type,
            DisplayName = name,
        };

    private static IRestrictedFieldsResolver EmptyRestrictions()
    {
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return restrictions;
    }

    private static PersonProfile Person(
        Guid tenant,
        Guid contactId,
        string fullName,
        bool isActive = true
    ) =>
        new()
        {
            TenantId = tenant,
            ContactId = contactId,
            FullName = fullName,
            IsActive = isActive,
        };

    private static OrganizationProfile Organization(
        Guid tenant,
        Guid contactId,
        string legalName,
        bool isActive = true
    ) =>
        new()
        {
            TenantId = tenant,
            ContactId = contactId,
            LegalName = legalName,
            IsActive = isActive,
        };

    private sealed class SqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public SqliteTestDatabase()
        {
            _connectionString =
                $"Data Source=file:party-contact-lookup-{Guid.NewGuid():N}?mode=memory&cache=shared";
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();
            using var context = CreateContext(Guid.Empty);
            context.Database.EnsureCreated();
        }

        public ContactsDbContext CreateContext(Guid tenantId)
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
