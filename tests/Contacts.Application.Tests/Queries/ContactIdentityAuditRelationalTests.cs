using Contacts.Application.Abstractions;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

public sealed class ContactIdentityAuditRelationalTests
{
    [Fact]
    public async Task Handler_RejectsMissingTenantWithoutQueryingAuditReader()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        var auditReader = Substitute.For<IContactIdentityAuditReader>();
        var handler = new GetContactIdentityAuditQueryHandler(
            currentUser,
            auditReader,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetContactIdentityAuditQuery(),
            CancellationToken.None
        );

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
            var personWithoutProfile = Contact(tenantId, ContactType.Person);
            var organizationWithoutProfile = Contact(tenantId, ContactType.Organization);
            var mismatchedPerson = Contact(tenantId, ContactType.Organization);
            var dualProfile = Contact(tenantId, ContactType.Person);
            var mismatchedTenant = Contact(tenantId, ContactType.Person);
            var foreignRoot = Contact(foreignTenantId, ContactType.Person);

            context.Contacts.AddRange(
                personWithoutProfile,
                organizationWithoutProfile,
                mismatchedPerson,
                dualProfile,
                mismatchedTenant,
                foreignRoot
            );

            context.PersonProfiles.AddRange(
                Person(tenantId, mismatchedPerson.Id),
                Person(tenantId, dualProfile.Id),
                Person(foreignTenantId, mismatchedTenant.Id),
                Person(tenantId, foreignRoot.Id)
            );
            context.OrganizationProfiles.Add(Organization(tenantId, dualProfile.Id));
            await context.SaveChangesAsync();
        }

        await using var auditContext = database.CreateContext(tenantId);
        var response = await new ContactIdentityAuditReader(auditContext).GetForTenantAsync(
            tenantId
        );

        Assert.Equal(2, response.PersonContactsWithoutMatchingProfile);
        Assert.Equal(2, response.OrganizationContactsWithoutMatchingProfile);
        // The mismatched Person profile is also counted as lacking a matching Person root.
        Assert.Equal(2, response.PersonProfilesWithoutMatchingContact);
        Assert.Equal(1, response.OrganizationProfilesWithoutMatchingContact);
        Assert.Equal(1, response.MismatchedPersonProfiles);
        Assert.Equal(1, response.MismatchedOrganizationProfiles);
        Assert.Equal(1, response.ContactsWithBothProfiles);
        Assert.Equal(2, response.TenantOwnershipMismatches);
    }

    private static Contact Contact(Guid tenantId, ContactType type) =>
        new()
        {
            TenantId = tenantId,
            Type = type,
            DisplayName = $"Contact {Guid.NewGuid():N}",
        };

    private static PersonProfile Person(Guid tenantId, Guid contactId) =>
        new()
        {
            TenantId = tenantId,
            ContactId = contactId,
            FirstName = "Test",
            LastName = "Person",
        };

    private static OrganizationProfile Organization(Guid tenantId, Guid contactId) =>
        new()
        {
            TenantId = tenantId,
            ContactId = contactId,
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

        public ContactsDbContext CreateContext(Guid tenantId)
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
