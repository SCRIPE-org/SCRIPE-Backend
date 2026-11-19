using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class CurrentUserServiceMembershipScopeTests
{
    private readonly Guid _homeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _memberTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _childOfMemberTenantId = Guid.Parse(
        "33333333-3333-3333-3333-333333333333"
    );

    [Fact]
    public async Task MembershipMode_SuppressesIncludeChildTenants_AndBlocksDescendantAccessAcrossCurrentUserAndDataScope()
    {
        var adminId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        context.Items[TenantContextRequestItemKeys.EffectiveRoles] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "MEMBER_MANAGER",
        };
        context.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "identity_context.switch",
            "crm.leads.view",
        };
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("hierarchy_path", $"/{_homeTenantId}/"),
                    new Claim("admin", "true"),
                },
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "identity_context.switch",
            "crm.leads.view",
        };
        permissionCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>>()!)
            .Returns(x =>
            {
                x[1] = cachedPerms;
                return true;
            });

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetHierarchyPathAsync(_childOfMemberTenantId, Arg.Any<CancellationToken>())
            .Returns($"/{_memberTenantId}/{_childOfMemberTenantId}/");
        hierarchyService
            .GetDescendantIdsAsync(_memberTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { _childOfMemberTenantId });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            idEncryption,
            permissionCache,
            hierarchyService
        );
        var dataScopeService = new DataScopeService(currentUser, hierarchyService);

        currentUser.IsMembershipContext.Should().BeTrue();
        currentUser.ContextTenantId.Should().Be(_memberTenantId);
        currentUser.IncludeChildTenants.Should().BeFalse();
        currentUser.CanAccessTenant(_memberTenantId).Should().BeTrue();
        currentUser.CanAccessTenant(_childOfMemberTenantId).Should().BeFalse();
        currentUser.CanAccessTenant(_homeTenantId).Should().BeFalse();

        var accessibleIds = await dataScopeService.GetAccessibleTenantIdsAsync("crm.leads.view");
        accessibleIds.Should().BeEquivalentTo([_memberTenantId]);
        await hierarchyService
            .DidNotReceive()
            .GetDescendantIdsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DrillDownMode_RetainsDescendantScope_InDataScopeService()
    {
        var adminId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.DrillDownMode;
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("hierarchy_path", $"/{_homeTenantId}/"),
                    new Claim("admin", "true"),
                },
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.drill_down",
            "crm.leads.view",
        };
        permissionCache
            .TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>>()!)
            .Returns(x =>
            {
                x[1] = cachedPerms;
                return true;
            });

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetDescendantIdsAsync(_memberTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { _childOfMemberTenantId });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            idEncryption,
            permissionCache,
            hierarchyService
        );
        var dataScopeService = new DataScopeService(currentUser, hierarchyService);

        currentUser.IsMembershipContext.Should().BeFalse();
        currentUser.ContextTenantId.Should().Be(_memberTenantId);

        var accessibleIds = await dataScopeService.GetAccessibleTenantIdsAsync("crm.leads.view");
        accessibleIds.Should().BeEquivalentTo([_memberTenantId, _childOfMemberTenantId]);
    }
}
