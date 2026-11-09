using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Repositories;

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyContactLookupRelationalTests
{
    [Theory]
    [InlineData(PartyType.Person)]
    [InlineData(PartyType.Organization)]
    public async Task Reader_returns_only_active_type_coherent_same_tenant_party_profiles(
        PartyType type
    )
    {
        var tenant = Guid.NewGuid();
        var foreignTenant = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();

        await using (var seed = database.CreateContext(Guid.Empty))
        {
            var matching = Party(tenant, type, type == PartyType.Person ? "أحمد" : "Northstar");
            var foreign = Party(foreignTenant, type, "Foreign");
            var mismatchedTenant = Party(tenant, type, "Wrong profile tenant");
            var mismatchedType = Party(
                tenant,
                type == PartyType.Person ? PartyType.Organization : PartyType.Person,
                "Wrong type"
            );
            var orphan = Party(tenant, type, "Missing profile");
            var deleted = Party(tenant, type, "Deleted");
            deleted.IsDeleted = true;
            var inactiveRoot = Party(tenant, type, "Inactive root");
            inactiveRoot.IsActive = false;
            var inactiveProfile = Party(tenant, type, "Inactive profile");
            seed.Parties.AddRange(
                matching,
                foreign,
                mismatchedTenant,
                mismatchedType,
                orphan,
                deleted,
                inactiveRoot,
                inactiveProfile
            );

            if (type == PartyType.Person)
            {
                seed.PartyPeople.AddRange(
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
                seed.PartyOrganizations.AddRange(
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
        Assert.Equal(type == PartyType.Person ? "أحمد" : "Northstar", result.DisplayName);
        Assert.Equal(
            tenant,
            await context
                .Parties.Where(p => p.Id == result.PartyId)
                .Select(p => p.TenantId)
                .SingleAsync()
        );

        if (type == PartyType.Organization)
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
                var party = Party(tenant, PartyType.Person, name);
                seed.Parties.Add(party);
                seed.PartyPeople.Add(Person(tenant, party.Id, name));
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
                .Parties.Where(party => party.TenantId == tenant && party.DisplayName == name)
                .Select(party => party.Id)
                .SingleAsync();
            var page = await reader.SearchAsync(tenant, PartyType.Person, 1, 1, query);
            Assert.Equal(1, page.TotalCount);
            var selected = Assert.Single(page.Items);
            Assert.Equal(name, selected.FullName);
            Assert.Equal(expectedPartyId, selected.PartyId);
        }

        var typoMatch = await reader.SearchAsync(tenant, PartyType.Person, 1, 20, "Prnce");
        Assert.Equal(1, typoMatch.TotalCount);
        Assert.Equal("Prince", Assert.Single(typoMatch.Items).FullName);

        var paged = await reader.SearchAsync(tenant, PartyType.Person, 1, 2, null);
        Assert.Equal(3, paged.TotalCount);
        Assert.Equal(2, paged.Items.Count);
        Assert.All(paged.Items, item => Assert.NotEqual(Guid.Empty, item.PartyId));
    }

    [Fact]
    public async Task Handler_requires_tenant_and_encrypts_canonical_party_id()
    {
        var tenant = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var reader = Substitute.For<IPartyContactLookupReader>();
        var currentUser = Substitute.For<ICurrentUser>();
        var encryptor = Substitute.For<IIdEncryptionService>();
        currentUser.TenantId.Returns(tenant);
        reader
            .SearchAsync(tenant, PartyType.Person, 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(
                new PagedResult<PartyContactLookupRecord>(
                    [new(partyId, PartyType.Person, "مريم", "مريم", null, DateTime.UtcNow)],
                    1,
                    1,
                    20,
                    mayHaveMoreResults: true
                )
            );
        encryptor.Encrypt(partyId).Returns("opaque-party-id");

        var handler = new GetPartyContactLookupQueryHandler(
            reader,
            currentUser,
            encryptor,
            EmptyRestrictions()
        );
        var result = await handler.Handle(new(PartyType.Person), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("opaque-party-id", Assert.Single(result.Value.Items).Id);
        Assert.True(result.Value.MayHaveMoreResults);
        await reader
            .Received(1)
            .SearchAsync(tenant, PartyType.Person, 1, 20, null, Arg.Any<CancellationToken>());

        currentUser.TenantId.Returns((Guid?)null);
        var denied = await handler.Handle(new(PartyType.Person), default);
        Assert.False(denied.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, denied.Error.Code);
        await reader
            .Received(1)
            .SearchAsync(
                Arg.Any<Guid>(),
                Arg.Any<PartyType>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(PartyType.Person, "FullName", "party-people")]
    [InlineData(PartyType.Organization, "LegalName", "party-organizations")]
    [InlineData(PartyType.Person, "DisplayName", "parties")]
    public async Task Handler_fails_closed_before_search_when_a_match_or_label_field_is_restricted(
        PartyType type,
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
                Arg.Any<PartyType>(),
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

        var result = await handler.Handle(new(PartyType.Person, int.MaxValue, 100), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        await reader
            .DidNotReceive()
            .SearchAsync(
                Arg.Any<Guid>(),
                Arg.Any<PartyType>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static Party Party(Guid tenant, PartyType type, string name) =>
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

    private static PartyPerson Person(
        Guid tenant,
        Guid partyId,
        string fullName,
        bool isActive = true
    ) =>
        new()
        {
            TenantId = tenant,
            PartyId = partyId,
            FullName = fullName,
            IsActive = isActive,
        };

    private static PartyOrganization Organization(
        Guid tenant,
        Guid partyId,
        string legalName,
        bool isActive = true
    ) =>
        new()
        {
            TenantId = tenant,
            PartyId = partyId,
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
