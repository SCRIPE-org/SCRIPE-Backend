using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

public sealed class ContactPointParentSoftDeleteRelationalTests
{
    [Fact]
    public async Task Contact_points_for_soft_deleted_contact_are_hidden_from_list_and_detail_without_deleting_children()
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
            var deletedParent = Contact(tenantId, "Soft deleted parent");
            var activeParent = Contact(tenantId, "Active parent");
            var foreignParent = Contact(foreignTenantId, "Foreign parent");
            deletedParentId = deletedParent.Id;

            var deletedParentContact = ContactPoint(
                tenantId,
                deletedParent.Id,
                "deleted@example.test"
            );
            var activeParentContact = ContactPoint(
                tenantId,
                activeParent.Id,
                "active@example.test"
            );
            var foreignContact = ContactPoint(
                foreignTenantId,
                foreignParent.Id,
                "foreign@example.test"
            );
            contactPointForDeletedParentId = deletedParentContact.Id;
            activeContactPointId = activeParentContact.Id;
            foreignContactPointId = foreignContact.Id;

            seed.Contacts.AddRange(deletedParent, activeParent, foreignParent);
            await seed.SaveChangesAsync();
            seed.ContactPoints.AddRange(deletedParentContact, activeParentContact, foreignContact);
            await seed.SaveChangesAsync();
        }

        await using (var softDelete = database.CreateContext(tenantId))
        {
            var parent = await softDelete.Contacts.SingleAsync(contact =>
                contact.Id == deletedParentId
            );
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
            Assert.Null(
                await readOnlyRepository.GetByIdReadOnlyAsync(contactPointForDeletedParentId)
            );
            Assert.Null(await readOnlyRepository.GetByIdReadOnlyAsync(foreignContactPointId));
            Assert.Empty(readOnlyContext.ChangeTracker.Entries<ContactPoint>());
        }

        var retainedChild = await queryContext
            .ContactPoints.IgnoreQueryFilters()
            .SingleAsync(contactPoint => contactPoint.Id == contactPointForDeletedParentId);
        Assert.False(retainedChild.IsDeleted);
    }

    [Fact]
    public async Task Contact_roles_and_relationships_for_soft_deleted_contacts_are_hidden_without_deleting_children()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var database = new SqliteTestDatabase();
        Guid deletedParentId;
        Guid deletedRoleId;
        Guid activeRoleId;
        Guid deletedSourceRelationshipId;
        Guid deletedTargetRelationshipId;
        Guid activeRelationshipId;
        Guid foreignRelationshipId;

        await using (var seed = database.CreateContext(tenantId))
        {
            var deletedParent = Contact(tenantId, "Deleted parent");
            var activeParent = Contact(tenantId, "Active parent");
            var activeTarget = Contact(tenantId, "Active target");
            var foreignSource = Contact(foreignTenantId, "Foreign source");
            var foreignTarget = Contact(foreignTenantId, "Foreign target");
            deletedParentId = deletedParent.Id;

            var deletedRole = Role(tenantId, deletedParent.Id);
            var activeRole = Role(tenantId, activeParent.Id);
            deletedRoleId = deletedRole.Id;
            activeRoleId = activeRole.Id;

            var deletedSourceRelationship = Relationship(
                tenantId,
                deletedParent.Id,
                activeTarget.Id
            );
            var deletedTargetRelationship = Relationship(
                tenantId,
                activeParent.Id,
                deletedParent.Id
            );
            var activeRelationship = Relationship(tenantId, activeParent.Id, activeTarget.Id);
            var foreignRelationship = Relationship(
                foreignTenantId,
                foreignSource.Id,
                foreignTarget.Id
            );
            deletedSourceRelationshipId = deletedSourceRelationship.Id;
            deletedTargetRelationshipId = deletedTargetRelationship.Id;
            activeRelationshipId = activeRelationship.Id;
            foreignRelationshipId = foreignRelationship.Id;

            seed.Contacts.AddRange(
                deletedParent,
                activeParent,
                activeTarget,
                foreignSource,
                foreignTarget
            );
            await seed.SaveChangesAsync();
            seed.ContactRoles.AddRange(deletedRole, activeRole);
            seed.ContactRelationships.AddRange(
                deletedSourceRelationship,
                deletedTargetRelationship,
                activeRelationship,
                foreignRelationship
            );
            await seed.SaveChangesAsync();
        }

        await using (var softDelete = database.CreateContext(tenantId))
        {
            var parent = await softDelete.Contacts.SingleAsync(contact =>
                contact.Id == deletedParentId
            );
            parent.IsDeleted = true;
            await softDelete.SaveChangesAsync();
        }

        await using var queryContext = database.CreateContext(tenantId);
        var roleRepository = new ContactRoleRepository(queryContext);
        var (roles, roleCount) = await roleRepository.GetPagedAsync(1, 20);
        Assert.Equal(1, roleCount);
        Assert.Equal(activeRoleId, Assert.Single(roles).Id);
        Assert.NotNull(await roleRepository.GetByIdAsync(activeRoleId));
        Assert.Null(await roleRepository.GetByIdAsync(deletedRoleId));

        var relationshipRepository = new ContactRelationshipRepository(queryContext);
        var (relationships, relationshipCount) = await relationshipRepository.GetPagedAsync(
            tenantId,
            1,
            20
        );
        Assert.Equal(1, relationshipCount);
        Assert.Equal(activeRelationshipId, Assert.Single(relationships).Id);
        Assert.NotNull(await relationshipRepository.GetByIdAsync(activeRelationshipId));
        Assert.Null(await relationshipRepository.GetByIdAsync(deletedSourceRelationshipId));
        Assert.Null(await relationshipRepository.GetByIdAsync(deletedTargetRelationshipId));
        Assert.Null(await relationshipRepository.GetByIdAsync(foreignRelationshipId));

        Assert.False(
            (
                await queryContext
                    .ContactRoles.IgnoreQueryFilters()
                    .SingleAsync(role => role.Id == deletedRoleId)
            ).IsDeleted
        );
        Assert.False(
            (
                await queryContext
                    .ContactRelationships.IgnoreQueryFilters()
                    .SingleAsync(relationship => relationship.Id == deletedSourceRelationshipId)
            ).IsDeleted
        );
        Assert.False(
            (
                await queryContext
                    .ContactRelationships.IgnoreQueryFilters()
                    .SingleAsync(relationship => relationship.Id == deletedTargetRelationshipId)
            ).IsDeleted
        );
    }

    private static Contact Contact(Guid tenantId, string displayName) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = displayName,
        };

    private static ContactPoint ContactPoint(Guid tenantId, Guid contactId, string value) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            Type = ContactPointType.Email,
            Value = value,
        };

    private static ContactRole Role(Guid tenantId, Guid contactId) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            RoleType = ContactRoleType.Customer,
            ValidFrom = DateTime.UtcNow,
        };

    private static ContactRelationship Relationship(
        Guid tenantId,
        Guid sourceContactId,
        Guid targetContactId
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SourceContactId = sourceContactId,
            TargetContactId = targetContactId,
            RelationshipType = ContactRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow,
        };

    private sealed class SqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString;

        public SqliteTestDatabase()
        {
            _connectionString =
                $"Data Source=file:contact-point-parent-soft-delete-{Guid.NewGuid():N}?mode=memory&cache=shared";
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
