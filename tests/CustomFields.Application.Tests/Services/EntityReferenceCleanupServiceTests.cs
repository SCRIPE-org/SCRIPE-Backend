using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// Wave 4 row 4.5. The write half of the EntityReference/UserReference lifecycle: clearing a reference
/// whose target row has been deleted.
///
/// <para>
/// These tests use the real <see cref="CustomFieldsDbContext"/> on the in-memory provider rather than
/// a mocked DbSet, because the two things most likely to go wrong here are both EF-level facts and
/// invisible to a mock: whether the ambient tenant query filter hides the rows that need clearing, and
/// whether clearing modifies the row rather than deleting it.
/// </para>
/// </summary>
public class EntityReferenceCleanupServiceTests
{
    private const string TargetKey = "hrms.staff-member";
    private const string OwnerKey = "contacts.person";

    private static readonly Guid TenantId = Guid.NewGuid();

    private static EntityReferenceCleanupService Service(CustomFieldsDbContext context) =>
        new(context, NullLogger<EntityReferenceCleanupService>.Instance);

    private static CustomFieldValue LegacyReference(
        Guid targetId,
        Guid? tenantId,
        string key = TargetKey
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CustomFieldId = Guid.NewGuid(),
            EntityTypeKey = OwnerKey,
            OwnerEntityId = Guid.NewGuid(),
            ValueTargetEntityTypeKey = key,
            ValueTargetEntityId = targetId,
        };

    private static EntityFieldValue CurrentReference(
        Guid targetId,
        Guid? tenantId,
        string key = TargetKey
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = OwnerKey,
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = Guid.NewGuid(),
            FieldVersionId = Guid.NewGuid(),
            ValueTargetEntityTypeKey = key,
            ValueTargetEntityId = targetId,
        };

    [Fact]
    public async Task ClearReferencesToAsync_NullsBothColumnsTogether_OnBothTables()
    {
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var legacy = LegacyReference(targetId, TenantId);
        var current = CurrentReference(targetId, TenantId);
        context.CustomFieldValues.Add(legacy);
        context.EntityFieldValues.Add(current);
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        result.CustomFieldValuesCleared.Should().Be(1);
        result.EntityFieldValuesCleared.Should().Be(1);
        result.Total.Should().Be(2);

        // BOTH columns, on BOTH rows. A half-cleared pair is the one state
        // EntityReferenceValueTypeHandler.Project cannot render and no caller can repair, so the
        // assertion is on both columns of both rows rather than on the counts alone.
        legacy.ValueTargetEntityTypeKey.Should().BeNull();
        legacy.ValueTargetEntityId.Should().BeNull();
        current.ValueTargetEntityTypeKey.Should().BeNull();
        current.ValueTargetEntityId.Should().BeNull();
    }

    [Fact]
    public async Task ClearReferencesToAsync_TenantLessScope_StillClearsTenantScopedReferences()
    {
        // THE REGRESSION TEST THIS WHOLE FILE EXISTS FOR.
        //
        // The live caller is EntityDeletedEventHandler, driven by OutboxProcessorJob -- a background
        // scope with no HttpContext, so ICurrentUser.TenantId is null and BaseDbContext's ambient
        // filter degenerates to (TenantId == null || TenantId == null): global rows only. The context
        // here is built with tenantId: null to reproduce exactly that scope, while the reference rows
        // carry a real tenant.
        //
        // Without IgnoreQueryFilters in the service this test fails by reporting a clean, successful
        // zero -- the single most dangerous shape of bug available here, because nothing errors, no
        // log line looks wrong, and every tenant's references silently stay dangling forever.
        var targetId = Guid.NewGuid();
        var databaseName = Guid.NewGuid().ToString("N");

        await using (var seed = CustomFieldsTestDbContextFactory.Create(TenantId, databaseName))
        {
            seed.CustomFieldValues.Add(LegacyReference(targetId, TenantId));
            seed.EntityFieldValues.Add(CurrentReference(targetId, TenantId));
            await seed.SaveChangesAsync();
        }

        await using var jobScope = CustomFieldsTestDbContextFactory.Create(
            tenantId: null,
            databaseName
        );
        var result = await Service(jobScope).ClearReferencesToAsync(TargetKey, targetId, default);

        result
            .Total.Should()
            .Be(2, "a tenant-less job scope must still clear a tenant-scoped tenant's references");

        // Re-read as the tenant to confirm the clear actually persisted, not merely that the service
        // counted rows it had loaded.
        await using var tenantScope = CustomFieldsTestDbContextFactory.Create(
            TenantId,
            databaseName
        );
        (await tenantScope.CustomFieldValues.SingleAsync()).ValueTargetEntityId.Should().BeNull();
        (await tenantScope.EntityFieldValues.SingleAsync()).ValueTargetEntityId.Should().BeNull();
    }

    [Fact]
    public async Task ClearReferencesToAsync_DoesNotDeleteTheValueRow_NorSoftDeleteIt()
    {
        // §5.3: this module clears, never deletes. The row keeps its identity, its owner, its
        // definition link and its audit state -- only the pointer goes. Deleting instead would destroy
        // the only evidence that the field was ever filled in.
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var legacy = LegacyReference(targetId, TenantId);
        var current = CurrentReference(targetId, TenantId);
        var legacyOwner = legacy.OwnerEntityId;
        var currentDefinitionId = current.FieldDefinitionId;
        context.CustomFieldValues.Add(legacy);
        context.EntityFieldValues.Add(current);
        await context.SaveChangesAsync();

        await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        var survivingLegacy = await context.CustomFieldValues.SingleAsync(v => v.Id == legacy.Id);
        var survivingCurrent = await context.EntityFieldValues.SingleAsync(v => v.Id == current.Id);

        survivingLegacy.IsDeleted.Should().BeFalse();
        survivingCurrent.IsDeleted.Should().BeFalse();
        survivingLegacy.OwnerEntityId.Should().Be(legacyOwner);
        survivingCurrent.FieldDefinitionId.Should().Be(currentDefinitionId);
    }

    [Fact]
    public async Task ClearReferencesToAsync_LeavesOtherValueColumnsUntouched()
    {
        // The method's contract is "null exactly these two columns and nothing else". A row that
        // happens to carry other data must come back with it intact.
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var value = CurrentReference(targetId, TenantId);
        value.ValueText = "kept";
        value.ValueNumber = 42m;
        value.ValueBoolean = true;
        context.EntityFieldValues.Add(value);
        await context.SaveChangesAsync();

        await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        value.ValueText.Should().Be("kept");
        value.ValueNumber.Should().Be(42m);
        (value.ValueBoolean == true).Should().BeTrue();
        value.ValueTargetEntityTypeKey.Should().BeNull();
        value.ValueTargetEntityId.Should().BeNull();
    }

    [Fact]
    public async Task ClearReferencesToAsync_DifferentTargetId_IsNotCleared()
    {
        var deletedTarget = Guid.NewGuid();
        var livingTarget = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var doomed = CurrentReference(deletedTarget, TenantId);
        var survivor = CurrentReference(livingTarget, TenantId);
        context.EntityFieldValues.AddRange(doomed, survivor);
        await context.SaveChangesAsync();

        var result = await Service(context)
            .ClearReferencesToAsync(TargetKey, deletedTarget, default);

        result.Total.Should().Be(1);
        doomed.ValueTargetEntityId.Should().BeNull();
        survivor
            .ValueTargetEntityId.Should()
            .Be(livingTarget, "a reference to a row that still exists must survive");
    }

    [Fact]
    public async Task ClearReferencesToAsync_SameIdUnderADifferentEntityTypeKey_IsNotCleared()
    {
        // The pair is the identity, not the id alone. Two entity types could in principle carry the
        // same Guid, and clearing on the id alone would take out an unrelated module's reference.
        var sharedId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var doomed = CurrentReference(sharedId, TenantId, TargetKey);
        var otherType = CurrentReference(sharedId, TenantId, "identity.customer-account");
        context.EntityFieldValues.AddRange(doomed, otherType);
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, sharedId, default);

        result.Total.Should().Be(1);
        doomed.ValueTargetEntityId.Should().BeNull();
        otherType.ValueTargetEntityId.Should().Be(sharedId);
        otherType.ValueTargetEntityTypeKey.Should().Be("identity.customer-account");
    }

    [Fact]
    public async Task ClearReferencesToAsync_IsIdempotent()
    {
        // The outbox is at-least-once and this handler has no dedup table, so a redelivery must be a
        // no-op rather than an error. Second pass reports zero because nothing still matches.
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        context.EntityFieldValues.Add(CurrentReference(targetId, TenantId));
        await context.SaveChangesAsync();

        var first = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);
        var second = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        first.Total.Should().Be(1);
        second.Total.Should().Be(0);
    }

    [Fact]
    public async Task ClearReferencesToAsync_AlsoClearsAReferenceHeldBySoftDeletedValueRow()
    {
        // IgnoreQueryFilters lifts the soft-delete filter as well as the tenant filter, and that is
        // wanted: a soft-deleted value row still holds a pointer at a row that no longer exists, and
        // leaving it stale would hand a dangling reference back to anyone who later restores it.
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var value = CurrentReference(targetId, TenantId);
        context.EntityFieldValues.Add(value);
        await context.SaveChangesAsync();

        context.EntityFieldValues.Remove(value);
        await context.SaveChangesAsync();
        value.IsDeleted.Should().BeTrue();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        result.Total.Should().Be(1);
        value.ValueTargetEntityTypeKey.Should().BeNull();
        value.ValueTargetEntityId.Should().BeNull();
    }

    [Fact]
    public async Task ClearReferencesToAsync_NoMatchingRows_ReportsZeroWithoutTouchingAnything()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var unrelated = CurrentReference(Guid.NewGuid(), TenantId);
        context.EntityFieldValues.Add(unrelated);
        await context.SaveChangesAsync();

        var result = await Service(context)
            .ClearReferencesToAsync(TargetKey, Guid.NewGuid(), default);

        result.Total.Should().Be(0);
        unrelated.ValueTargetEntityId.Should().NotBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ClearReferencesToAsync_BlankEntityTypeKey_ClearsNothing(string blankKey)
    {
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        context.EntityFieldValues.Add(CurrentReference(targetId, TenantId));
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(blankKey, targetId, default);

        result
            .Total.Should()
            .Be(0, "a blank key cannot identify a target, so no clearing could be correct");
    }

    [Fact]
    public async Task ClearReferencesToAsync_EmptyGuid_ClearsNothing()
    {
        // Guid.Empty is a real value a corrupt row could hold, so the guard matters: without it an
        // event carrying an empty id would clear every corrupt row at once under some other key.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var corrupt = CurrentReference(Guid.Empty, TenantId);
        context.EntityFieldValues.Add(corrupt);
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, Guid.Empty, default);

        result.Total.Should().Be(0);
        corrupt.ValueTargetEntityId.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task ClearReferencesToAsync_ClearsEveryRowPointingAtTheSameTarget()
    {
        // A single deleted row can be referenced from many owner records -- a manager referenced by
        // every direct report. All of them must clear in one pass, not just the first.
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        for (var i = 0; i < 5; i++)
        {
            context.EntityFieldValues.Add(CurrentReference(targetId, TenantId));
            context.CustomFieldValues.Add(LegacyReference(targetId, TenantId));
        }
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        result.EntityFieldValuesCleared.Should().Be(5);
        result.CustomFieldValuesCleared.Should().Be(5);
        (await context.EntityFieldValues.CountAsync(v => v.ValueTargetEntityId != null))
            .Should()
            .Be(0);
        (await context.CustomFieldValues.CountAsync(v => v.ValueTargetEntityId != null))
            .Should()
            .Be(0);
    }

    [Fact]
    public async Task ClearReferencesToAsync_ClearsAcrossTenants_BecauseAGuidIdentifiesOneRowGlobally()
    {
        // The clear deliberately carries no tenant predicate: entityId is a Guid, so it already
        // identifies exactly one row across every tenant. This pins the consequence -- if a reference
        // to the deleted row somehow sits under a different tenant, it is still a reference to a row
        // that is gone and is still cleared. A tenant predicate could only ever fail to clear a
        // genuinely dangling reference; it could never protect a live one.
        var targetId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId: null);
        var mine = CurrentReference(targetId, TenantId);
        var theirs = CurrentReference(targetId, otherTenant);
        var globalRow = CurrentReference(targetId, null);
        context.EntityFieldValues.AddRange(mine, theirs, globalRow);
        await context.SaveChangesAsync();

        var result = await Service(context).ClearReferencesToAsync(TargetKey, targetId, default);

        result.Total.Should().Be(3);
        mine.ValueTargetEntityId.Should().BeNull();
        theirs.ValueTargetEntityId.Should().BeNull();
        globalRow.ValueTargetEntityId.Should().BeNull();
    }

    [Fact]
    public async Task ClearReferencesToAsync_RelationalProvider_ClearsMatchingRowsAndPreservesConcurrentTargetReplacement()
    {
        var deletedTarget = Guid.NewGuid();
        var liveReplacementTarget = Guid.NewGuid();
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        static SqlServerCustomFieldsDbContext CreateSqliteContext(
            SqliteConnection conn,
            Guid? tenantId
        )
        {
            var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
                .UseSqlite(conn)
                .Options;
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            return new SqlServerCustomFieldsDbContext(options, new DatabaseOptions(), currentUser);
        }

        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        Guid clearedLegacyId;
        Guid clearedCurrentId;
        Guid concurrentlyReplacedCurrentId;
        await using (var seed = CreateSqliteContext(connection, TenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = TenantId,
                    EntityTypeKey = OwnerKey,
                    Key = "manager",
                    LabelEn = "Manager",
                    ValueType = CustomFieldValueType.EntityReference,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = TenantId,
                    EntityTypeKey = OwnerKey,
                    StableKey = "manager",
                    LabelEn = "Manager",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    Status = FieldVersionStatus.Published,
                    ValueType = CustomFieldValueType.EntityReference,
                }
            );
            var legacy = LegacyReference(deletedTarget, TenantId);
            legacy.CustomFieldId = fieldId;
            var clearedCurrent = CurrentReference(deletedTarget, TenantId);
            clearedCurrent.FieldDefinitionId = fieldId;
            clearedCurrent.FieldVersionId = versionId;
            var replacedCurrent = CurrentReference(deletedTarget, TenantId);
            replacedCurrent.FieldDefinitionId = fieldId;
            replacedCurrent.FieldVersionId = versionId;
            clearedLegacyId = legacy.Id;
            clearedCurrentId = clearedCurrent.Id;
            concurrentlyReplacedCurrentId = replacedCurrent.Id;
            seed.CustomFieldValues.Add(legacy);
            seed.EntityFieldValues.AddRange(clearedCurrent, replacedCurrent);
            await seed.SaveChangesAsync();
        }

        await using var cleanupContext = CreateSqliteContext(connection, tenantId: null);
        // Simulate a stale tracked snapshot inside the cleanup scope before the concurrent write commits.
        _ = await cleanupContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == concurrentlyReplacedCurrentId);

        await using (var concurrentWriter = CreateSqliteContext(connection, TenantId))
        {
            var row = await concurrentWriter.EntityFieldValues.SingleAsync(v =>
                v.Id == concurrentlyReplacedCurrentId
            );
            row.ValueTargetEntityTypeKey = "organization.team";
            row.ValueTargetEntityId = liveReplacementTarget;
            await concurrentWriter.SaveChangesAsync();
        }

        var result = await Service(cleanupContext)
            .ClearReferencesToAsync(TargetKey, deletedTarget, default);

        result.CustomFieldValuesCleared.Should().Be(1);
        result.EntityFieldValuesCleared.Should().Be(1);

        await using var verify = CreateSqliteContext(connection, TenantId);
        var verifyLegacy = await verify.CustomFieldValues.SingleAsync(v => v.Id == clearedLegacyId);
        verifyLegacy.ValueTargetEntityTypeKey.Should().BeNull();
        verifyLegacy.ValueTargetEntityId.Should().BeNull();

        var verifyCleared = await verify.EntityFieldValues.SingleAsync(v =>
            v.Id == clearedCurrentId
        );
        verifyCleared.ValueTargetEntityTypeKey.Should().BeNull();
        verifyCleared.ValueTargetEntityId.Should().BeNull();

        var verifyReplaced = await verify.EntityFieldValues.SingleAsync(v =>
            v.Id == concurrentlyReplacedCurrentId
        );
        verifyReplaced.ValueTargetEntityTypeKey.Should().Be("organization.team");
        verifyReplaced.ValueTargetEntityId.Should().Be(liveReplacementTarget);
    }
}
