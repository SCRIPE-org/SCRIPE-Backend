using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests for <c>MR-08</c> dynamic feature toggle lifecycle (<c>false -&gt; true</c>):
/// verifies immediate live authorization denial under unexpired credentials/caches while
/// <see cref="TenantPermissionManager"/> preserves custom <see cref="RolePermission"/>
/// <c>ScopeOverride</c> and <c>RestrictedFieldsJson</c> metadata intact for instant restoration.
/// </summary>
public sealed class DynamicFeatureToggleLifecycleTests
{
    private sealed class StubProvider(params PermissionDefinition[] definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => definitions.FirstOrDefault()?.RequiredModule ?? "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    private static PermissionDefinition Def(
        string resource,
        string action,
        string module,
        string? requiredFeature = null,
        bool isGloballyAvailable = false
    ) =>
        new(
            Resource: resource,
            Action: action,
            DescriptionEn: $"{resource}.{action}",
            DescriptionAr: $"{resource}.{action}",
            NameEn: $"{resource}.{action}",
            NameAr: $"{resource}.{action}",
            RequiredModule: module,
            RequiredFeature: requiredFeature,
            PlatformOnly: false,
            IsGloballyAvailable: isGloballyAvailable
        );

    [Fact]
    public async Task DynamicFeatureToggle_MR08_DeniesImmediatelyOnFalse_AndPreservesRolePermissionMetadataOnReEnable()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var profilePermId = Guid.NewGuid();
        var crmPermId = Guid.NewGuid();

        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        db.Permissions.AddRange(
            new Permission
            {
                Id = profilePermId,
                Resource = "profile",
                Action = "view",
                RequiredModule = "Identity",
                IsActive = true,
            },
            new Permission
            {
                Id = crmPermId,
                Resource = "crm.opportunities",
                Action = "read",
                RequiredModule = "CRM",
                RequiredFeature = "CRM.Enabled",
                IsActive = true,
            }
        );
        db.Roles.Add(
            new Role
            {
                Id = roleId,
                TenantId = tenantId,
                Code = "CUSTOM_CRM",
                NameEn = "Custom CRM",
                NameAr = "مخصص",
                IsActive = true,
            }
        );
        var customRp = new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = roleId,
            PermissionId = crmPermId,
            ScopeOverride = "hierarchy",
            RestrictedFieldsJson = "[\"estimatedAmount\",\"closeNotes\"]",
            IsActive = true,
        };
        db.RolePermissions.Add(customRp);
        await db.SaveChangesAsync();

        var tenantPool = new HashSet<Guid> { profilePermId, crmPermId };
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ => tenantPool.ToList());
        tenantPermRepo
            .GetAllIncludingDeletedAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([]);
        tenantPermRepo
            .When(r =>
                r.HardDeletePermissionsFromTenantsAsync(
                    Arg.Any<IEnumerable<Guid>>(),
                    Arg.Any<IEnumerable<Guid>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci =>
            {
                foreach (var id in ci.ArgAt<IEnumerable<Guid>>(1))
                    tenantPool.Remove(id);
            });
        tenantPermRepo
            .When(r =>
                r.AddRangeAsync(
                    Arg.Any<IEnumerable<TenantPermission>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci =>
            {
                foreach (var tp in ci.ArgAt<IEnumerable<TenantPermission>>(0))
                    tenantPool.Add(tp.PermissionId);
            });

        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => db.SaveChangesAsync());

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("profile", "view", "Identity", isGloballyAvailable: true),
                Def("crm.opportunities", "read", "CRM", requiredFeature: "CRM.Enabled")
            ),
        ]);

        var crmEnabled = true;
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(_ => crmEnabled);

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(false);
        permCache
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(["profile.view", "crm.opportunities.read"]);
        permCache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>()).Returns([]);

        var authHandler = new PermissionAuthorizationHandler(permCache, featureChecker, catalog);
        var manager = new TenantPermissionManager(
            tenantPermRepo,
            new PermissionRepository(db),
            new RolePermissionRepository(db),
            unitOfWork,
            NullLogger<TenantPermissionManager>.Instance,
            catalog
        );

        // 1. Initial enabled state -> authorized
        var ctxBefore = CreateAuthContext("crm.opportunities.read", adminId, tenantId);
        await ((IAuthorizationHandler)authHandler).HandleAsync(ctxBefore);
        ctxBefore.HasSucceeded.Should().BeTrue();

        // 2. Toggle CRM.Enabled = false (JWT & permCache still hold crm.opportunities.read) -> immediate 403
        crmEnabled = false;
        var ctxDisabled = CreateAuthContext("crm.opportunities.read", adminId, tenantId);
        await ((IAuthorizationHandler)authHandler).HandleAsync(ctxDisabled);
        ctxDisabled.HasSucceeded.Should().BeFalse();

        // Sync removes CRM from tenant pool while preserving custom RolePermission metadata intact
        await manager.SyncPermissionsForModulesAsync(
            tenantId,
            ["Identity"],
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CRM.Enabled"] = "false",
            },
            adminId
        );
        tenantPool.Should().NotContain(crmPermId);
        var persistedWhileDisabled = await db
            .RolePermissions.AsNoTracking()
            .SingleAsync(rp => rp.Id == customRp.Id);
        persistedWhileDisabled.IsDeleted.Should().BeFalse();
        persistedWhileDisabled.ScopeOverride.Should().Be("hierarchy");
        persistedWhileDisabled
            .RestrictedFieldsJson.Should()
            .Be("[\"estimatedAmount\",\"closeNotes\"]");

        // 3. Toggle CRM.Enabled = true -> instant re-grant and authorization with metadata untouched
        crmEnabled = true;
        await manager.SyncPermissionsForModulesAsync(
            tenantId,
            ["Identity", "CRM"],
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CRM.Enabled"] = "true",
            },
            adminId
        );
        tenantPool.Should().Contain(crmPermId);
        var ctxRestored = CreateAuthContext("crm.opportunities.read", adminId, tenantId);
        await ((IAuthorizationHandler)authHandler).HandleAsync(ctxRestored);
        ctxRestored.HasSucceeded.Should().BeTrue();
    }

    private static AuthorizationHandlerContext CreateAuthContext(
        string permission,
        Guid adminId,
        Guid tenantId
    )
    {
        var claims = new List<Claim>
        {
            new("principal_type", "user"),
            new("admin", "true"),
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
            new("tenantId", tenantId.ToString()),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        var httpContext = new DefaultHttpContext { User = principal };
        return new AuthorizationHandlerContext(
            [new PermissionRequiredAttribute(permission)],
            principal,
            httpContext
        );
    }
}
