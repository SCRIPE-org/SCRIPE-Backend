using AstraFlow.Assertions;
using Core.Application.Abstractions;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Pins the properties that make <see cref="FakeCurrentUser"/> worth having. The thirteen fakes
/// it replaced were useless because they were permissive; a replacement that quietly drifts back
/// toward permissive, or that simplifies away one of the distinctions production draws, would
/// leave every denial test in this folder asserting against a strawman.
/// </summary>
public sealed class FakeCurrentUserContractTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Authenticated_ShouldDenyEverythingByDefault()
    {
        var user = FakeCurrentUser.Authenticated();

        user.HasPermission("anything.view").Should().BeFalse();
        user.HasRole("ANY_ROLE").Should().BeFalse();
        user.IsSuperUser.Should().BeFalse();
        user.IsSystemProtectedUser.Should().BeFalse();
        user.Permissions.Should().BeEmpty();
        user.Roles.Should().BeEmpty();
        user.RestrictedFields.Should().BeEmpty();
        user.PermissionScopes.Should().BeEmpty();
        user.TenantId.Should().BeNull();
        user.CanAccessTenant(TenantA).Should().BeFalse();
        user.HasPermissionForTenant("anything.view", TenantA).Should().BeFalse();
    }

    [Fact]
    public void WithPermissions_ShouldGrantOnlyWhatWasNamed()
    {
        var user = FakeCurrentUser.Authenticated().WithPermissions("staff-members.view");

        user.HasPermission("staff-members.view").Should().BeTrue();
        user.HasPermission("staff-members.update").Should().BeFalse();
        user.HasPermission("users.view").Should().BeFalse();
    }

    [Fact]
    public void SuperUser_ShouldNotImplyAnyPermission()
    {
        // The single most important fidelity property. Production's HasPermission is a lookup in
        // the cached permission set and consults nothing else, so a Super User who was never
        // granted a permission genuinely does not hold it. A fake that short-circuited this would
        // hide every handler gate a Super User is legitimately subject to.
        var user = FakeCurrentUser.SuperUser();

        user.IsSuperUser.Should().BeTrue();
        user.HasPermission("staff-members.view").Should().BeFalse();
    }

    [Fact]
    public void IsSuperUser_ShouldBeDerivedFromRolesRatherThanSetIndependently()
    {
        FakeCurrentUser.Authenticated().WithRoles("SUPER_USER").IsSuperUser.Should().BeTrue();
        FakeCurrentUser
            .Authenticated()
            .WithRoles("SYSTEM_SUPER_USER")
            .IsSuperUser.Should()
            .BeTrue();
        FakeCurrentUser.Authenticated().WithRoles("TENANT_USER").IsSuperUser.Should().BeFalse();
    }

    [Fact]
    public void ContextTenantId_ShouldStayInertWithoutTheDrillDownPermission()
    {
        var withoutDrillDown = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantB)
            .WithTenantContext(TenantA);

        withoutDrillDown.ContextTenantId.Should().BeNull();
        withoutDrillDown.TenantId.Should().Be(TenantB);
        withoutDrillDown.CanAccessTenant(TenantA).Should().BeFalse();

        var withDrillDown = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantB)
            .WithPermissions(FakeCurrentUser.DrillDownPermission)
            .WithTenantContext(TenantA);

        withDrillDown.ContextTenantId.Should().Be(TenantA);
        withDrillDown.TenantId.Should().Be(TenantA);
        withDrillDown.CanAccessTenant(TenantA).Should().BeTrue();
    }

    [Fact]
    public void CanAccessTenant_ShouldRefuseAnotherTenantAndSystemLevelRows()
    {
        var user = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        user.CanAccessTenant(TenantA).Should().BeTrue();
        user.CanAccessTenant(TenantB).Should().BeFalse();

        // Null target means a system-level row, reachable only by the system protected user.
        user.CanAccessTenant(null).Should().BeFalse();
        FakeCurrentUser.SuperUser().ForTenant(TenantA).CanAccessTenant(null).Should().BeFalse();
        FakeCurrentUser.SystemProtectedUser().CanAccessTenant(null).Should().BeTrue();
        FakeCurrentUser.SystemProtectedUser().CanAccessTenant(TenantA).Should().BeTrue();
    }

    [Fact]
    public void IncludeChildTenants_ShouldRequireAHierarchyPath()
    {
        // Production refuses to widen scope for a caller who was never granted a hierarchy path,
        // so merely asking for hierarchy scope achieves nothing.
        FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .IncludingChildTenants()
            .IncludeChildTenants.Should()
            .BeFalse();

        var withPath = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithHierarchyPath($"/{TenantA}/")
            .IncludingChildTenants();

        withPath.IncludeChildTenants.Should().BeTrue();
        withPath.CanAccessTenant(TenantB).Should().BeTrue();
    }

    [Fact]
    public void HasPermissionForTenant_ShouldRequireBothThePermissionAndTenantReach()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("products.view");

        user.HasPermissionForTenant("products.view", TenantA).Should().BeTrue();
        user.HasPermissionForTenant("products.view", TenantB).Should().BeFalse();
        user.HasPermissionForTenant("products.update", TenantA).Should().BeFalse();
        user.HasPermissionForTenant("products.view", null).Should().BeFalse();
    }

    [Fact]
    public void Anonymous_ShouldHoldNothingEvenWhenGrantsAreApplied()
    {
        // Mirrors production: every authorization lookup short-circuits on a missing user id, so
        // an unauthenticated caller cannot carry authority however it was configured.
        var user = FakeCurrentUser
            .Anonymous()
            .WithPermissions("staff-members.view")
            .WithRoles("SUPER_USER");

        user.IsAuthenticated.Should().BeFalse();
        user.HasPermission("staff-members.view").Should().BeFalse();
        user.IsSuperUser.Should().BeFalse();
        user.Permissions.Should().BeEmpty();
    }

    [Fact]
    public void WithScopeAndRestrictedFields_ShouldSurfaceOnTheInterface()
    {
        ICurrentUser user = FakeCurrentUser
            .Authenticated()
            .WithScope("products.view", "all_tenants")
            .WithRestrictedFields("users", "salary", "ssn");

        user.PermissionScopes["products.view"].Should().Be("all_tenants");
        user.RestrictedFields["users"].Should().BeEquivalentTo("salary", "ssn");
        user.RestrictedFields.Should().NotContainKey("products");
    }
}
