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

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyIdentityAuditRelationalTests
{
    [Fact]
    public async Task Handler_RejectsMissingTenantWithoutQueryingAuditReader()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        var auditReader = Substitute.For<IPartyIdentityAuditReader>();
        var handler = new GetPartyIdentityAuditQueryHandler(
            currentUser,
            auditReader,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(new GetPartyIdentityAuditQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await auditReader
            .DidNotReceive()
            .GetForTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reader_ReportsOnlyIntegrityConditionsRelatedToRequestedTenant()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();
        await using (var context = database.CreateContext(tenantId))
        {
            var personWithoutProfile = Party(tenantId, PartyType.Person);
            var organizationWithoutProfile = Party(tenantId, PartyType.Organization);
            var mismatchedPerson = Party(tenantId, PartyType.Organization);
            var dualProfile = Party(tenantId, PartyType.Person);
            var mismatchedTenant = Party(tenantId, PartyType.Person);
            var foreignRoot = Party(foreignTenantId, PartyType.Person);

            context.Parties.AddRange(
                personWithoutProfile,
                organizationWithoutProfile,
                mismatchedPerson,
                dualProfile,
                mismatchedTenant,
                foreignRoot
            );

            context.PartyPeople.AddRange(
                Person(tenantId, mismatchedPerson.Id),
                Person(tenantId, dualProfile.Id),
                Person(foreignTenantId, mismatchedTenant.Id),
                Person(tenantId, foreignRoot.Id)
            );
            context.PartyOrganizations.Add(Organization(tenantId, dualProfile.Id));
            await context.SaveChangesAsync();
        }

        await using var auditContext = database.CreateContext(tenantId);
        var response = await new PartyIdentityAuditReader(auditContext).GetForTenantAsync(tenantId);

        Assert.Equal(2, response.PersonPartiesWithoutMatchingProfile);
        Assert.Equal(2, response.OrganizationPartiesWithoutMatchingProfile);
        // The mismatched Person profile is also counted as lacking a matching Person root.
        Assert.Equal(2, response.PersonProfilesWithoutMatchingParty);
        Assert.Equal(1, response.OrganizationProfilesWithoutMatchingParty);
        Assert.Equal(1, response.MismatchedPersonProfiles);
        Assert.Equal(1, response.MismatchedOrganizationProfiles);
        Assert.Equal(1, response.PartiesWithBothProfiles);
        Assert.Equal(2, response.TenantOwnershipMismatches);
    }

    private static Party Party(Guid tenantId, PartyType type) =>
        new()
        {
            TenantId = tenantId,
            Type = type,
            DisplayName = $"Party {Guid.NewGuid():N}",
        };

    private static PartyPerson Person(Guid tenantId, Guid partyId) =>
        new()
        {
            TenantId = tenantId,
            PartyId = partyId,
            FirstName = "Test",
            LastName = "Person",
        };

    private static PartyOrganization Organization(Guid tenantId, Guid partyId) =>
        new()
        {
            TenantId = tenantId,
            PartyId = partyId,
            LegalName = "Test Organization",
        };

    private sealed class SqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public SqliteTestDatabase()
        {
            _connectionString =
                $"Data Source=file:party-audit-{Guid.NewGuid():N}?mode=memory&cache=shared";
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
            var currentUser = NSubstitute.Substitute.For<ICurrentUser>();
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
