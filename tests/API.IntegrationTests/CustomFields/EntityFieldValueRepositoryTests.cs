using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 1 Step 1.4 (task 2): IEntityFieldValueRepository.GetByOwnersAsync against a
/// real Postgres -- proves the bulk Contains(ownerIds) query returns exactly the
/// EntityFieldValue rows for the requested owner set and entity type, scoped to the
/// active tenant, and nothing else: not a different owner, not a different entity
/// type, not a different tenant's row. Seeds FieldDefinition/FieldVersion/
/// EntityFieldValue rows directly (bypassing SaveEntityCustomFieldValuesCommandHandler
/// entirely), same "direct DbContext seeding, no mocks" idiom as
/// DualWriteIntegrationTests and BackfillFieldDefinitionsIntegrationTests in this same
/// directory -- this test targets the repository method in isolation, nothing in this
/// wave calls GetByOwnersAsync yet (that is Task 5's job).
/// </summary>
[Collection("DatabaseCollection")]
public sealed class EntityFieldValueRepositoryTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";
    private const string OtherEntityTypeKey = "contacts.organization";

    public EntityFieldValueRepositoryTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task GetByOwnersAsync_ShouldReturnOnlyMatchingRows_ForRequestedOwnersAndEntityType()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();

        var ownerA = Guid.NewGuid(); // requested, 2 fields
        var ownerB = Guid.NewGuid(); // requested, 1 field
        var unrequestedOwner = Guid.NewGuid(); // same tenant/entity type, NOT in the requested owner set

        Guid fieldOneId,
            fieldOneVersionId,
            fieldTwoId,
            fieldTwoVersionId;
        Guid otherEntityTypeFieldId,
            otherEntityTypeVersionId;
        Guid otherTenantFieldId,
            otherTenantVersionId;

        await using (var seedContext = CreateCustomFieldsContext(tenantId))
        {
            (fieldOneId, fieldOneVersionId) = await SeedFieldAsync(
                seedContext,
                tenantId,
                EntityTypeKey,
                "field_one"
            );
            (fieldTwoId, fieldTwoVersionId) = await SeedFieldAsync(
                seedContext,
                tenantId,
                EntityTypeKey,
                "field_two"
            );
            (otherEntityTypeFieldId, otherEntityTypeVersionId) = await SeedFieldAsync(
                seedContext,
                tenantId,
                OtherEntityTypeKey,
                "org_field"
            );

            seedContext.EntityFieldValues.AddRange(
                // Owner A: 2 fields -- both should come back.
                NewValue(
                    tenantId,
                    EntityTypeKey,
                    ownerA,
                    fieldOneId,
                    fieldOneVersionId,
                    "owner-a field-one"
                ),
                NewValue(
                    tenantId,
                    EntityTypeKey,
                    ownerA,
                    fieldTwoId,
                    fieldTwoVersionId,
                    "owner-a field-two"
                ),
                // Owner B: 1 field -- should come back.
                NewValue(
                    tenantId,
                    EntityTypeKey,
                    ownerB,
                    fieldOneId,
                    fieldOneVersionId,
                    "owner-b field-one"
                ),
                // Same tenant, same entity type, but an owner NOT in the requested set -- must be excluded.
                NewValue(
                    tenantId,
                    EntityTypeKey,
                    unrequestedOwner,
                    fieldOneId,
                    fieldOneVersionId,
                    "unrequested-owner"
                ),
                // Same tenant, requested owner, but a DIFFERENT entity type -- must be excluded.
                NewValue(
                    tenantId,
                    OtherEntityTypeKey,
                    ownerA,
                    otherEntityTypeFieldId,
                    otherEntityTypeVersionId,
                    "unrelated-entity-type"
                )
            );

            await seedContext.SaveChangesAsync();
        }

        // A row belonging to an entirely different tenant -- must be excluded by the
        // global tenant query filter even though owner id and entity type key match.
        await using (var otherTenantContext = CreateCustomFieldsContext(otherTenantId))
        {
            (otherTenantFieldId, otherTenantVersionId) = await SeedFieldAsync(
                otherTenantContext,
                otherTenantId,
                EntityTypeKey,
                "field_one"
            );

            otherTenantContext.EntityFieldValues.Add(
                NewValue(
                    otherTenantId,
                    EntityTypeKey,
                    ownerA,
                    otherTenantFieldId,
                    otherTenantVersionId,
                    "unrelated-tenant"
                )
            );

            await otherTenantContext.SaveChangesAsync();
        }

        await using var readContext = CreateCustomFieldsContext(tenantId);
        var repository = new EntityFieldValueRepository(readContext);

        var result = await repository.GetByOwnersAsync(EntityTypeKey, new[] { ownerA, ownerB });

        result.Should().HaveCount(3);
        result.Should().OnlyContain(v => v.TenantId == tenantId);
        result.Should().OnlyContain(v => v.EntityTypeKey == EntityTypeKey);
        result.Should().OnlyContain(v => v.OwnerEntityId == ownerA || v.OwnerEntityId == ownerB);

        result
            .Where(v => v.OwnerEntityId == ownerA)
            .Select(v => v.ValueText)
            .Should()
            .BeEquivalentTo(new[] { "owner-a field-one", "owner-a field-two" });
        result
            .Where(v => v.OwnerEntityId == ownerB)
            .Select(v => v.ValueText)
            .Should()
            .BeEquivalentTo(new[] { "owner-b field-one" });

        result.Should().NotContain(v => v.OwnerEntityId == unrequestedOwner);
        result.Should().NotContain(v => v.ValueText == "unrelated-entity-type");
        result.Should().NotContain(v => v.ValueText == "unrelated-tenant");
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    private static EntityFieldValue NewValue(
        Guid tenantId,
        string entityTypeKey,
        Guid ownerId,
        Guid fieldDefinitionId,
        Guid fieldVersionId,
        string valueText
    )
    {
        return new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = entityTypeKey,
            OwnerEntityId = ownerId,
            FieldDefinitionId = fieldDefinitionId,
            FieldVersionId = fieldVersionId,
            ValueText = valueText,
        };
    }

    /// <summary>
    /// Seeds a minimal Published FieldDefinition + FieldVersion pair directly (no
    /// command handler involved) -- just enough to satisfy EntityFieldValue's real
    /// FieldDefinitionId/FieldVersionId FKs (both IsRequired per
    /// EntityFieldValueConfiguration). Business-rule validity (e.g. entity type
    /// registration) is irrelevant here since this test targets the repository's
    /// read query, not field lifecycle rules.
    /// </summary>
    private static async Task<(Guid FieldDefinitionId, Guid FieldVersionId)> SeedFieldAsync(
        PostgreSqlCustomFieldsDbContext context,
        Guid tenantId,
        string entityTypeKey,
        string stableKey
    )
    {
        var fieldDefinitionId = Guid.NewGuid();
        var fieldVersionId = Guid.NewGuid();

        context.FieldDefinitions.Add(
            new FieldDefinition
            {
                Id = fieldDefinitionId,
                TenantId = tenantId,
                EntityTypeKey = entityTypeKey,
                StableKey = stableKey,
                LabelEn = stableKey,
                Status = FieldDefinitionStatus.Published,
                CurrentVersionNumber = 1,
            }
        );

        context.FieldVersions.Add(
            new FieldVersion
            {
                Id = fieldVersionId,
                TenantId = tenantId,
                FieldDefinitionId = fieldDefinitionId,
                VersionNumber = 1,
                ValueType = CustomFieldValueType.Text,
                Status = FieldVersionStatus.Published,
                PublishedAtUtc = DateTime.UtcNow,
            }
        );

        await context.SaveChangesAsync();

        return (fieldDefinitionId, fieldVersionId);
    }

    /// <summary>
    /// The caller every context in this file is built with. Grants nothing: these tests drive
    /// EntityFieldValueRepository directly, and the only thing the DbContext reads from the
    /// current user is <c>TenantId</c> for its tenant query filter.
    /// </summary>
    private static FakeCurrentUser RepositoryUser(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("entity-field-value-repository-integration-test")
            .ForTenant(tenantId);

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            new DatabaseOptions
            {
                Provider = "PostgreSql",
                ConnectionString = Factory.ConnectionString,
            },
            RepositoryUser(tenantId)
        );
    }
}
