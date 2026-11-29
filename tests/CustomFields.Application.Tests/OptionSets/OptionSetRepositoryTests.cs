using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence.Repositories;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// P-4 repository behaviour, against the REAL EF configurations through the in-memory provider -- so
/// the ambient tenant query filter is actually exercised rather than mocked.
/// </summary>
public class OptionSetRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();

    private static OptionSet Set(Guid? tenantId, string stableKey, bool systemManaged = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StableKey = stableKey,
            LabelEn = stableKey,
            IsSystemManaged = systemManaged,
        };

    // ── StableKeyExistsAsync ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StableKeyExistsAsync_IsTrue_ForTheCallersOwnTenantRow()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        await repo.AddAsync(Set(TenantId, "countries"));
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries")).Should().BeTrue();
    }

    [Fact]
    public async Task StableKeyExistsAsync_IsTrue_ForAPlatformOwnedRow_SeenByAPlatformCaller()
    {
        // THE CASE THAT MATTERS. A unique index over a nullable TenantId is auto-filtered to
        // "TenantId IS NOT NULL" on SqlServer and Oracle and treats NULLs as distinct on PostgreSql,
        // so two platform-owned sets sharing a key get ZERO database protection on any provider. This
        // check IS the enforcement for them -- there is no second line of defence to fall back on.
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId: null);
        var repo = new OptionSetRepository(context);
        await repo.AddAsync(Set(null, "countries"));
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries")).Should().BeTrue();
    }

    [Fact]
    public async Task StableKeyExistsAsync_IsTrue_WhenATenantKeyWouldShadowAPlatformKey()
    {
        // Deliberately one row-set WIDER than the unique index: a tenant key that shadows a platform
        // key of the same name would make "the set called countries" ambiguous on every import, export
        // and bind-by-key path, so it is refused rather than silently resolved.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        await repo.AddAsync(Set(null, "countries"));
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries")).Should().BeTrue();
    }

    [Fact]
    public async Task StableKeyExistsAsync_IsFalse_ForAnotherTenantsRow()
    {
        // Tenant isolation cuts both ways: another tenant's key does not occupy this tenant's, which
        // is exactly what the (TenantId, StableKey) index says.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        await repo.AddAsync(Set(OtherTenantId, "countries"));
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries")).Should().BeFalse();
    }

    [Fact]
    public async Task StableKeyExistsAsync_IncludesSoftDeletedRows()
    {
        // The index has no soft-delete filter, so a soft-deleted row still occupies its key.
        // Excluding it here would let this check pass and then have SaveChanges throw.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        var set = Set(TenantId, "countries");
        await repo.AddAsync(set);
        await context.SaveChangesAsync();

        repo.Delete(set);
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries")).Should().BeTrue();
    }

    [Fact]
    public async Task StableKeyExistsAsync_ExcludesTheRowBeingEdited()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        var set = Set(TenantId, "countries");
        await repo.AddAsync(set);
        await context.SaveChangesAsync();

        (await repo.StableKeyExistsAsync("countries", set.Id)).Should().BeFalse();
    }

    // ── GetAllVisibleAsync ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetAllVisibleAsync_ReturnsOwnAndPlatformSets_ButNotAnotherTenants()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetRepository(context);
        var own = Set(TenantId, "age_groups");
        var platform = Set(null, "countries");
        var foreign = Set(OtherTenantId, "hidden");
        await repo.AddAsync(own);
        await repo.AddAsync(platform);
        await repo.AddAsync(foreign);
        await context.SaveChangesAsync();

        var result = await repo.GetAllVisibleAsync();

        result.Select(s => s.Id).Should().BeEquivalentTo([own.Id, platform.Id]);
    }

    // ── GetMaxVersionNumberAsync ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetMaxVersionNumberAsync_IsZero_WhenTheSetHasNoVersions()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetVersionRepository(context);

        (await repo.GetMaxVersionNumberAsync(Guid.NewGuid())).Should().Be(0);
    }

    [Fact]
    public async Task GetMaxVersionNumberAsync_CountsSoftDeletedVersions()
    {
        // The (OptionSetId, VersionNumber) unique index has no filter, so a soft-deleted v2 still
        // occupies 2 -- reissuing it would fail at SaveChanges, and two item lists would answer to the
        // same version number in an export.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetVersionRepository(context);
        var setId = Guid.NewGuid();

        var v1 = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetId = setId,
            VersionNumber = 1,
        };
        var v2 = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetId = setId,
            VersionNumber = 2,
        };
        await repo.AddAsync(v1);
        await repo.AddAsync(v2);
        await context.SaveChangesAsync();

        repo.Delete(v2);
        await context.SaveChangesAsync();

        (await repo.GetMaxVersionNumberAsync(setId)).Should().Be(2);
    }

    // ── CountBoundFieldVersionsIgnoringTenantAsync ──────────────────────────────────────────────

    [Fact]
    public async Task CountBoundFieldVersions_SeesAnotherTenantsBinding_ToAPlatformSet()
    {
        // The delete gate's whole point. A Super Admin's ambient tenant is null, so a tenant-filtered
        // count would return zero here and the delete would proceed -- leaving that tenant's field
        // pointing at a version that no longer resolves.
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId: null);
        var versions = new OptionSetVersionRepository(context);
        var setId = Guid.NewGuid();

        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = setId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
        };
        await versions.AddAsync(version);

        context.FieldVersions.Add(
            new FieldVersion
            {
                Id = Guid.NewGuid(),
                TenantId = OtherTenantId,
                FieldDefinitionId = Guid.NewGuid(),
                VersionNumber = 1,
                OptionSetVersionId = version.Id,
            }
        );
        await context.SaveChangesAsync();

        (await versions.CountBoundFieldVersionsIgnoringTenantAsync(setId)).Should().Be(1);
    }

    [Fact]
    public async Task CountBoundFieldVersions_IsZero_WhenNothingIsBound()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId: null);
        var versions = new OptionSetVersionRepository(context);
        var setId = Guid.NewGuid();

        await versions.AddAsync(
            new OptionSetVersion
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                OptionSetId = setId,
                VersionNumber = 1,
            }
        );
        await context.SaveChangesAsync();

        (await versions.CountBoundFieldVersionsIgnoringTenantAsync(setId)).Should().Be(0);
    }

    // ── GetByVersionIdIncludingDeletedAsync ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetByVersionIdIncludingDeletedAsync_SeesTheRowStillOccupyingAKey()
    {
        // What the Draft-edit path depends on: without seeing the soft-deleted row, re-adding its key
        // would insert a second row with the same key and fail the unfiltered unique index.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new OptionSetItemRepository(context);
        var versionId = Guid.NewGuid();

        var item = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetVersionId = versionId,
            Key = "u18",
            LabelEn = "Under 18",
        };
        await repo.AddAsync(item);
        await context.SaveChangesAsync();

        repo.Delete(item);
        await context.SaveChangesAsync();

        (await repo.GetByVersionIdAsync(versionId)).Should().BeEmpty();
        (await repo.GetByVersionIdIncludingDeletedAsync(versionId))
            .Select(i => i.Key)
            .Should()
            .Equal("u18");
    }
}
