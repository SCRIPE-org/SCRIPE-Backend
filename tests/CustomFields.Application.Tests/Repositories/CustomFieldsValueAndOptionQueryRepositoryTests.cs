using AstraFlow.Assertions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence.Repositories;

namespace CustomFields.Application.Tests.Repositories;

/// <summary>
/// Repository boundary tests covering the cross-tenant migration and reconciliation query
/// methods moved into <c>CustomFields.Infrastructure</c>.
/// </summary>
public sealed class CustomFieldsValueAndOptionQueryRepositoryTests
{
    private static readonly Guid ActiveTenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();

    [Fact]
    public async Task CustomFieldValueRepository_MigrationAndReconciliationQueries_FilterCorrectlyIgnoringTenant()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(ActiveTenantId);
        var repo = new CustomFieldValueRepository(context);

        var dateDefId = Guid.NewGuid();
        var otherDefId = Guid.NewGuid();
        var excludedId = Guid.NewGuid();
        var activeDateId = Guid.NewGuid();
        var otherTenantDateId = Guid.NewGuid();

        context.CustomFieldValues.AddRange(
            new CustomFieldValue
            {
                Id = activeDateId,
                TenantId = ActiveTenantId,
                CustomFieldId = dateDefId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            new CustomFieldValue
            {
                Id = otherTenantDateId,
                TenantId = OtherTenantId,
                CustomFieldId = dateDefId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            },
            new CustomFieldValue
            {
                Id = excludedId,
                TenantId = ActiveTenantId,
                CustomFieldId = dateDefId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                CustomFieldId = dateDefId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 4, 0, 0, 0, DateTimeKind.Utc),
                ValueDateOnly = new DateOnly(2026, 1, 4),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = ActiveTenantId,
                CustomFieldId = otherDefId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = OtherTenantId,
                CustomFieldId = dateDefId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                ValueDate = new DateTime(2026, 1, 6, 0, 0, 0, DateTimeKind.Utc),
                IsDeleted = true,
            }
        );
        await context.SaveChangesAsync();

        var allLive = await repo.GetAllLiveIgnoringTenantAsync();
        allLive.Should().HaveCount(5);

        var dateBatch = await repo.GetDateValueBatchForMigrationIgnoringTenantAsync(
            [dateDefId],
            [excludedId],
            10
        );
        dateBatch
            .Select(v => v.Id)
            .Should()
            .BeEquivalentTo([activeDateId, otherTenantDateId], o => o.IgnoringCollectionOrder());

        var reconciled = await repo.GetForReconciliationIgnoringTenantAsync(
            "contacts.person",
            ActiveTenantId,
            10
        );
        reconciled.Should().OnlyContain(v => !v.IsDeleted && v.EntityTypeKey == "contacts.person");
        reconciled
            .Select(v => v.TenantId)
            .Should()
            .OnlyContain(t => t == ActiveTenantId || t == null);
    }

    [Fact]
    public async Task EntityFieldValueAndOptionRepositories_QueriesRespectTenantScopeDeletedAndChunking()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(ActiveTenantId);
        var entityValueRepo = new EntityFieldValueRepository(context);
        var optionRepo = new FieldOptionRepository(context);
        var childOptionRepo = new EntityFieldValueOptionRepository(context);

        var defId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var excludedId = Guid.NewGuid();
        var matchId = Guid.NewGuid();

        context.EntityFieldValues.AddRange(
            new EntityFieldValue
            {
                Id = matchId,
                TenantId = ActiveTenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = defId,
                FieldVersionId = versionId,
                ValueDate = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            new EntityFieldValue
            {
                Id = excludedId,
                TenantId = OtherTenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = defId,
                FieldVersionId = versionId,
                ValueDate = new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc),
            },
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = ActiveTenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = defId,
                FieldVersionId = versionId,
                ValueDate = new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc),
                IsDeleted = true,
            }
        );

        var ownOptId = Guid.NewGuid();
        var globalOptId = Guid.NewGuid();
        context.FieldOptions.AddRange(
            new FieldOption
            {
                Id = ownOptId,
                TenantId = ActiveTenantId,
                FieldVersionId = versionId,
                Key = "own",
                LabelEn = "Own",
                SortOrder = 0,
            },
            new FieldOption
            {
                Id = globalOptId,
                TenantId = null,
                FieldVersionId = versionId,
                Key = "global",
                LabelEn = "Global",
                SortOrder = 1,
            },
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = OtherTenantId,
                FieldVersionId = versionId,
                Key = "other",
                LabelEn = "Other",
                SortOrder = 2,
            },
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = ActiveTenantId,
                FieldVersionId = versionId,
                Key = "deleted",
                LabelEn = "Deleted",
                SortOrder = 3,
                IsDeleted = true,
            }
        );

        var chunkParentIds = new List<Guid>(505);
        for (var i = 0; i < 505; i++)
        {
            var parentId = Guid.NewGuid();
            chunkParentIds.Add(parentId);
            context.EntityFieldValueOptions.Add(
                new EntityFieldValueOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = OtherTenantId,
                    EntityFieldValueId = parentId,
                    FieldOptionId = ownOptId,
                    SortOrder = i,
                    OptionLabelSnapshot = "Own",
                }
            );
        }

        await context.SaveChangesAsync();

        var batch = await entityValueRepo.GetDateValueBatchForMigrationIgnoringTenantAsync(
            [versionId],
            [excludedId],
            10
        );
        batch.Should().ContainSingle(v => v.Id == matchId);

        var reconciled = await entityValueRepo.GetForReconciliationIgnoringTenantAsync(
            "contacts.person",
            ActiveTenantId,
            10
        );
        reconciled.Should().ContainSingle(v => v.Id == matchId);

        var tenantOptions = await optionRepo.GetForReconciliationByTenantIgnoringFilterAsync(
            ActiveTenantId,
            10
        );
        tenantOptions
            .Select(o => o.Id)
            .Should()
            .BeEquivalentTo([ownOptId, globalOptId], o => o.IgnoringCollectionOrder());

        (await childOptionRepo.GetByEntityFieldValueIdsIgnoringTenantAsync(Array.Empty<Guid>()))
            .Should()
            .BeEmpty();

        var chunkedChildren = await childOptionRepo.GetByEntityFieldValueIdsIgnoringTenantAsync(
            chunkParentIds
        );
        chunkedChildren.Should().HaveCount(505);
    }
}
