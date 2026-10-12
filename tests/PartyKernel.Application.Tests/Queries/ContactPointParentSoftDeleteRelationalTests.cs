using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Repositories;

namespace PartyKernel.Application.Tests.Queries;

public sealed class ContactPointParentSoftDeleteRelationalTests
{
    [Fact]
    public async Task Contact_points_for_soft_deleted_party_are_hidden_from_list_and_detail_without_deleting_children()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();
        Guid deletedParentId;
        Guid contactPointForDeletedParentId;
        Guid activeContactPointId;
        Guid foreignContactPointId;

        await using (var seed = database.CreateContext(tenantId))
        {
            var deletedParent = Party(tenantId, "Soft deleted parent");
            var activeParent = Party(tenantId, "Active parent");
            var foreignParent = Party(foreignTenantId, "Foreign parent");
            deletedParentId = deletedParent.Id;

            var deletedParentContact = ContactPoint(tenantId, deletedParent.Id, "deleted@example.test");
            var activeParentContact = ContactPoint(tenantId, activeParent.Id, "active@example.test");
            var foreignContact = ContactPoint(foreignTenantId, foreignParent.Id, "foreign@example.test");
            contactPointForDeletedParentId = deletedParentContact.Id;
            activeContactPointId = activeParentContact.Id;
            foreignContactPointId = foreignContact.Id;

            seed.Parties.AddRange(deletedParent, activeParent, foreignParent);
            await seed.SaveChangesAsync();
            seed.ContactPoints.AddRange(deletedParentContact, activeParentContact, foreignContact);
            await seed.SaveChangesAsync();
        }

        await using (var softDelete = database.CreateContext(tenantId))
        {
            var parent = await softDelete.Parties.SingleAsync(party => party.Id == deletedParentId);
            parent.IsDeleted = true;
            await softDelete.SaveChangesAsync();
        }

        await using var queryContext = database.CreateContext(tenantId);
        var repository = new ContactPointRepository(queryContext);

        var (items, totalCount) = await repository.GetPagedAsync(1, 20);

        Assert.Equal(1, totalCount);
        Assert.Equal(activeContactPointId, Assert.Single(items).Id);
        Assert.NotNull(await repository.GetByIdAsync(activeContactPointId));
        Assert.Null(await repository.GetByIdAsync(contactPointForDeletedParentId));
        Assert.Null(await repository.GetByIdAsync(foreignContactPointId));

        await using (var readOnlyContext = database.CreateContext(tenantId))
        {
            var readOnlyRepository = new ContactPointRepository(readOnlyContext);
            Assert.NotNull(await readOnlyRepository.GetByIdReadOnlyAsync(activeContactPointId));
            Assert.Null(await readOnlyRepository.GetByIdReadOnlyAsync(contactPointForDeletedParentId));
            Assert.Null(await readOnlyRepository.GetByIdReadOnlyAsync(foreignContactPointId));
            Assert.Empty(readOnlyContext.ChangeTracker.Entries<ContactPoint>());
        }

        var retainedChild = await queryContext.ContactPoints
            .IgnoreQueryFilters()
            .SingleAsync(contactPoint => contactPoint.Id == contactPointForDeletedParentId);
        Assert.False(retainedChild.IsDeleted);
    }

    private static Party Party(Guid tenantId, string displayName) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        Type = PartyType.Person,
        DisplayName = displayName,
    };

    private static ContactPoint ContactPoint(Guid tenantId, Guid partyId, string value) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        PartyId = partyId,
        Type = ContactPointType.Email,
        Value = value,
    };

    private sealed class SqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public SqliteTestDatabase()
        {
            _connectionString = $"Data Source=file:contact-point-parent-soft-delete-{Guid.NewGuid():N}?mode=memory&cache=shared";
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
                currentUser);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class SqlitePartyKernelDbContext(
        DbContextOptions<SqlitePartyKernelDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser currentUser) : PartyKernelDbContext(options, databaseOptions, currentUser)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var rowVersion = entityType.FindProperty("RowVersion");
                if (rowVersion is not null && rowVersion.ClrType == typeof(byte[]))
                {
                    rowVersion.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                    rowVersion.SetDefaultValue(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });
                }
            }
        }
    }
}
