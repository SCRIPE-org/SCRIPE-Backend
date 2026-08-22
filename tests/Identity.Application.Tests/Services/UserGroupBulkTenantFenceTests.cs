using FluentAssertions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Identity.Application.Tests.Services;

/// <summary>
/// The tenant fence on <c>UserGroupRepository</c>'s two bulk writes.
///
/// <para>
/// WHAT WAS BROKEN. Both bulk writes cascade into <c>AdminUserGroups</c> — the non-cascade path
/// HARD-DELETES its rows, and the cascade path reads it to choose admins to deactivate.
/// <c>AdminUserGroup</c> is a junction with no <c>TenantId</c> column, so
/// <c>BaseDbContext.ApplyTenantFilters</c> attaches no query filter to it and none can be attached.
/// Meanwhile the id lists arriving at these methods were unfenced from both directions: the
/// filter-based handlers read them via <c>GetPagedAsync</c>, which starts from
/// <c>AsNoTrackingIgnoreFilters()</c> and applied no tenant predicate at all when given no tenant
/// argument, and the id-list handlers decrypted them straight out of the request.
/// </para>
///
/// <para>
/// The group soft-delete was always contained — it goes through <c>AsQueryable()</c>, which keeps the
/// ambient filter. The junction cleanup was not. So one request with an empty filter could strip
/// every admin in every tenant out of every group they belonged to, by hard delete, while correctly
/// reporting how few groups it had soft-deleted.
/// </para>
///
/// <para>
/// WHY THESE TESTS TAKE THE SHAPE THEY DO, which is worth reading before adding to them. The
/// in-memory provider does not implement <c>ExecuteUpdateAsync</c>, and both methods call it. A test
/// therefore cannot drive either method to completion. What it CAN do is exploit the early return:
/// when the fence rejects every requested id, the method returns 0 <b>before</b> reaching the first
/// <c>ExecuteUpdateAsync</c>. Without the fence the same call proceeds and throws. So each test below
/// is red without the fix for a structural reason, not because of a hand-picked assertion — and it
/// still gets to assert the property that matters, that the foreign junction rows survive.
/// </para>
///
/// <para>
/// The consequence, stated so nobody reads more into a green run than it earns: the MIXED case — some
/// ids the caller owns, some it does not — is NOT covered here, because it reaches
/// <c>ExecuteUpdateAsync</c>. Only integration coverage on a relational provider can reach it, and
/// there is no relational test provider anywhere in this solution.
/// </para>
/// </summary>
public class UserGroupBulkTenantFenceTests
{
    private static readonly Guid CallerTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ForeignTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>
    /// One database shared by the seeding context and the acting context, so the repository reads
    /// rows a different context wrote — the way production does. Each test gets its own name.
    /// </summary>
    private readonly string _dbName = Guid.NewGuid().ToString("N");

    private static UserGroup Group(Guid? tenantId, string code) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = code,
            NameAr = code,
            Code = code,
        };

    /// <summary>
    /// Seeds through a PLATFORM-scoped context (ambient tenant null). Writes are not filtered, so
    /// this is the only way to plant another tenant's rows — and it is also the shape that makes the
    /// test honest: the foreign rows genuinely exist in the database the caller is reading.
    /// </summary>
    private (Guid ForeignGroupId, Guid ForeignJunctionId, Guid OwnGroupId) Seed()
    {
        using var seeder = IdentityTestDbContextFactory.Create(tenantId: null, databaseName: _dbName);

        var foreign = Group(ForeignTenant, "foreign-group");
        var own = Group(CallerTenant, "own-group");
        var platform = Group(null, "platform-group");
        seeder.Set<UserGroup>().AddRange(foreign, own, platform);

        var foreignJunction = new AdminUserGroup
        {
            Id = Guid.NewGuid(),
            AdminId = Guid.NewGuid(),
            UserGroupId = foreign.Id,
        };
        seeder.Set<AdminUserGroup>().Add(foreignJunction);

        seeder.SaveChanges();
        return (foreign.Id, foreignJunction.Id, own.Id);
    }

    private UserGroupRepository RepositoryFor(Guid? tenantId) =>
        new(IdentityTestDbContextFactory.Create(tenantId, _dbName));

    private async Task<bool> ForeignJunctionSurvives(Guid junctionId)
    {
        // Read through a PLATFORM context: a caller-tenant context could not see the row either way,
        // so asserting its survival from inside the caller's scope would prove nothing.
        await using var reader = IdentityTestDbContextFactory.Create(null, _dbName);
        return await reader.Set<AdminUserGroup>().AnyAsync(j => j.Id == junctionId);
    }

    [Fact]
    public async Task BulkDelete_RefusesAnotherTenantsGroup_AndLeavesItsJunctionRowsIntact()
    {
        var (foreignGroupId, foreignJunctionId, _) = Seed();
        var repository = RepositoryFor(CallerTenant);

        var deleted = await repository.BulkDeleteAsync([foreignGroupId], cascadeAdmins: false);

        deleted.Should().Be(0, "no group the caller may act on was named");
        (await ForeignJunctionSurvives(foreignJunctionId)).Should().BeTrue(
            "the junction table carries no tenant filter, so the id list is the only thing "
            + "standing between another tenant's memberships and a hard delete");
    }

    [Fact]
    public async Task BulkDelete_WithCascade_AlsoRefusesAnotherTenantsGroup()
    {
        // The cascade path reads the same unfenced junction table to pick admins to soft-delete, so
        // it needs the fence for the same reason the non-cascade path does.
        var (foreignGroupId, foreignJunctionId, _) = Seed();
        var repository = RepositoryFor(CallerTenant);

        var deleted = await repository.BulkDeleteAsync([foreignGroupId], cascadeAdmins: true);

        deleted.Should().Be(0);
        (await ForeignJunctionSurvives(foreignJunctionId)).Should().BeTrue();
    }

    [Fact]
    public async Task BulkUpdateStatus_RefusesAnotherTenantsGroup()
    {
        var (foreignGroupId, foreignJunctionId, _) = Seed();
        var repository = RepositoryFor(CallerTenant);

        var updated = await repository.BulkUpdateStatusAsync(
            [foreignGroupId], isActive: false, cascadeAdmins: true);

        updated.Should().Be(0);
        (await ForeignJunctionSurvives(foreignJunctionId)).Should().BeTrue(
            "deactivating another tenant's admins is the same boundary crossing as deleting them");
    }

    [Fact]
    public async Task BulkDelete_RefusesAGroupThatDoesNotExistAtAll()
    {
        // An id the caller invented is indistinguishable from an id it may not see, and both must
        // reach the same early return rather than falling through to the cascade.
        Seed();
        var repository = RepositoryFor(CallerTenant);

        var deleted = await repository.BulkDeleteAsync([Guid.NewGuid()], cascadeAdmins: false);

        deleted.Should().Be(0);
    }

    [Fact]
    public async Task AnEmptyIdList_IsRefusedBeforeAnyQuery()
    {
        Seed();
        var repository = RepositoryFor(CallerTenant);

        (await repository.BulkDeleteAsync([], cascadeAdmins: true)).Should().Be(0);
        (await repository.BulkUpdateStatusAsync([], isActive: false)).Should().Be(0);
    }

    [Fact]
    public async Task TheFenceAdmitsTheCallersOwnGroup_SoItIsNotRefusingEverything()
    {
        // The vacuity guard. Every other test here asserts a refusal, and a fence that rejected its
        // own tenant's rows would satisfy all of them while breaking the feature outright. This one
        // proves the fence lets an owned id through -- observable because passing it means the method
        // gets PAST the early return and reaches ExecuteUpdateAsync, which the in-memory provider
        // does not implement and therefore throws on. The throw is the evidence; there is no other
        // way to observe it on this provider.
        var (_, _, ownGroupId) = Seed();
        var repository = RepositoryFor(CallerTenant);

        var act = async () => await repository.BulkDeleteAsync([ownGroupId], cascadeAdmins: false);

        await act.Should().ThrowAsync<InvalidOperationException>(
            "an owned id must survive the fence and reach the bulk write");
    }

    [Fact]
    public async Task APlatformOwnedGroup_IsStillReachableByATenantCaller_WhichIsNotFixedHere()
    {
        // NOT an endorsement -- a pin on known, deliberately-unchanged behaviour. The ambient filter
        // is `TenantId == null || TenantId == CurrentTenantId`, so platform rows are visible to every
        // tenant, and the fence inherits that. Narrowing it here for user groups alone would leave
        // the same hole everywhere else while making this one class look like the rule.
        //
        // Same throw-as-evidence mechanism as the test above: reaching ExecuteUpdateAsync proves the
        // id survived the fence. If a future change makes platform rows platform-admin-only, this
        // test flips to expecting 0 and that change is a deliberate edit here rather than a silent
        // behavioural drift.
        using var seeder = IdentityTestDbContextFactory.Create(null, _dbName);
        var platform = Group(null, "platform-only");
        seeder.Set<UserGroup>().Add(platform);
        seeder.SaveChanges();

        var repository = RepositoryFor(CallerTenant);

        var act = async () => await repository.BulkDeleteAsync([platform.Id], cascadeAdmins: false);

        await act.Should().ThrowAsync<InvalidOperationException>(
            "a platform-owned group still passes the fence for a tenant caller today");
    }
}
