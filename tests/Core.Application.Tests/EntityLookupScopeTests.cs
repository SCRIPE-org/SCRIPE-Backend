using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// The predicate the whole lookup seam's tenancy guarantee reduces to. Small enough to reason about,
/// which is the point — every provider, present and future, is constrained by exactly these four
/// lines, so they are pinned directly rather than only through the registry.
/// </summary>
public class EntityLookupScopeTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    [Fact]
    public void A_tenant_bounded_scope_admits_its_own_tenants_rows()
    {
        EntityLookupScope.ForTenants([TenantA]).Permits(TenantA).Should().BeTrue();
    }

    [Fact]
    public void A_tenant_bounded_scope_rejects_another_tenants_rows()
    {
        EntityLookupScope.ForTenants([TenantA]).Permits(TenantB).Should().BeFalse();
    }

    [Fact]
    public void A_tenant_bounded_scope_admits_every_tenant_it_lists()
    {
        // Hierarchy and drill-down both resolve to several tenants, and the predicate must admit all
        // of them rather than only the first.
        var scope = EntityLookupScope.ForTenants([TenantA, TenantB]);

        scope.Permits(TenantA).Should().BeTrue();
        scope.Permits(TenantB).Should().BeTrue();
    }

    [Fact]
    public void A_tenant_bounded_scope_rejects_a_platform_owned_row()
    {
        // The leak this whole change exists to close. BaseDbContext's ambient filter is
        // "TenantId == null OR TenantId == CurrentTenantId" and its own comment says null rows are
        // "visible to all" — correct for shared CONFIGURATION, wrong for a referenceable RECORD.
        EntityLookupScope.ForTenants([TenantA]).Permits(null).Should().BeFalse();
    }

    [Fact]
    public void A_tenant_bounded_scope_never_allows_platform_rows()
    {
        EntityLookupScope.ForTenants([TenantA]).AllowsPlatformRows.Should().BeFalse();
    }

    [Fact]
    public void A_platform_wide_scope_admits_platform_owned_rows()
    {
        // The other direction, asserted so that a fix which simply dropped every null-tenant row
        // everywhere cannot pass: platform records belong to platform admins, not to nobody.
        EntityLookupScope.PlatformWide.Permits(null).Should().BeTrue();
        EntityLookupScope.PlatformWide.AllowsPlatformRows.Should().BeTrue();
    }

    [Fact]
    public void A_platform_wide_scope_admits_any_tenants_rows()
    {
        // It is reached only for all_tenants held by a principal with no home tenant. The ambient EF
        // filter still caps what such a caller actually receives until they drill down; this type does
        // not add a second, contradictory cap.
        EntityLookupScope.PlatformWide.Permits(TenantA).Should().BeTrue();
        EntityLookupScope.PlatformWide.Permits(TenantB).Should().BeTrue();
    }

    [Fact]
    public void A_scope_bounded_to_zero_tenants_cannot_be_constructed()
    {
        // Deliberately unrepresentable. A deny-everything scope would flow through the seam and surface
        // as an empty picker, and an empty picker is a false statement — "there are no staff members" —
        // rendered as a normal result. Making the state impossible is what forces the registry to
        // REFUSE such a caller instead of quietly serving them nothing.
        var construct = () => EntityLookupScope.ForTenants([]);

        construct.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void The_two_platform_facts_cannot_disagree()
    {
        // AllowsPlatformRows is derived from TenantIds rather than stored beside it, so "unrestricted
        // by tenant" and "may see platform rows" are one fact. Stored separately, the combination that
        // leaks — no tenant restriction plus platform rows allowed for a tenant caller — would be the
        // easiest one to write by accident.
        EntityLookupScope.PlatformWide.TenantIds.Should().BeNull();
        EntityLookupScope.PlatformWide.AllowsPlatformRows.Should().BeTrue();

        var bounded = EntityLookupScope.ForTenants([TenantA]);
        bounded.TenantIds.Should().NotBeNull();
        bounded.AllowsPlatformRows.Should().BeFalse();
    }
}
