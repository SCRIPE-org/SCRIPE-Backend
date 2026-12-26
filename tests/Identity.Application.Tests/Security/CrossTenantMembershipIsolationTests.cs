using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Constants;
using Core.Application.Services;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression and adversarial tests covering <c>MR-07</c> cross-tenant standing membership
/// <see cref="UserGroupRestriction"/> isolation and <c>PAT ∩ MembershipMode</c> boundaries.
/// </summary>
public sealed class CrossTenantMembershipIsolationTests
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
        bool platformOnly = false,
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
            PlatformOnly: platformOnly,
            IsGloballyAvailable: isGloballyAvailable
        );

    [Fact]
    public async Task StandingMembership_MR07_IsolatesCrossTenantUserGroupRestrictionsAcrossExplicitAndMirroredModes()
    {
        var adminId = Guid.NewGuid();
        var homeTenantA = Guid.NewGuid();
        var targetTenantB = Guid.NewGuid();
        var unrelatedTenantC = Guid.NewGuid();

        var crmLeadPermId = Guid.NewGuid();
        var crmOppPermId = Guid.NewGuid();
        var adminsPermId = Guid.NewGuid();
        var contactsPermId = Guid.NewGuid();

        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        db.Tenants.AddRange(
            new Tenant
            {
                Id = homeTenantA,
                Code = "HOME_A",
                Name = "Home A",
                IsActive = true,
            },
            new Tenant
            {
                Id = targetTenantB,
                Code = "TARGET_B",
                Name = "Target B",
                IsActive = true,
            },
            new Tenant
            {
                Id = unrelatedTenantC,
                Code = "OTHER_C",
                Name = "Other C",
                IsActive = true,
            }
        );
        db.Permissions.AddRange(
            new Permission
            {
                Id = crmLeadPermId,
                Resource = "crm.leads",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            },
            new Permission
            {
                Id = crmOppPermId,
                Resource = "crm.opportunities",
                Action = "read",
                RequiredModule = "CRM",
                IsActive = true,
            },
            new Permission
            {
                Id = adminsPermId,
                Resource = "users",
                Action = "view",
                RequiredModule = "Identity",
                IsActive = true,
            },
            new Permission
            {
                Id = contactsPermId,
                Resource = "contacts",
                Action = "view",
                RequiredModule = "Contacts",
                IsActive = true,
            }
        );
        db.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantB,
                PermissionId = crmLeadPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantB,
                PermissionId = crmOppPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantB,
                PermissionId = adminsPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantB,
                PermissionId = contactsPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );

        var homeRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "HOME_CRM_ROLE",
            NameEn = "Home CRM",
            NameAr = "مبيعات",
            TenantId = homeTenantA,
            IsActive = true,
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "T_SCRIPE_CRM_MANAGER",
            NameEn = "Target CRM",
            NameAr = "مدير مبيعات",
            TenantId = targetTenantB,
            IsActive = true,
        };
        db.Roles.AddRange(homeRole, targetRole);
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = homeRole.Id,
                PermissionId = crmLeadPermId,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = homeRole.Id,
                PermissionId = crmOppPermId,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = targetRole.Id,
                PermissionId = crmLeadPermId,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = targetRole.Id,
                PermissionId = crmOppPermId,
                IsActive = true,
            }
        );

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = homeTenantA,
            Username = "cross_tenant_member",
            Email = "member@home-a.local",
            PasswordHash = "h",
            IsActive = true,
        };
        db.Users.Add(admin);
        db.UserRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                RoleId = homeRole.Id,
                IsActive = true,
            }
        );

        var homeGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenantA,
            Code = "GRP_HOME_A",
            NameEn = "Home Cap",
            NameAr = "تقييد أ",
            IsActive = true,
        };
        var targetGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenantB,
            Code = "GRP_TARGET_B",
            NameEn = "Target Cap",
            NameAr = "تقييد ب",
            IsActive = true,
        };
        var otherGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            TenantId = unrelatedTenantC,
            Code = "GRP_OTHER_C",
            NameEn = "Other Cap",
            NameAr = "تقييد ج",
            IsActive = true,
        };
        db.UserGroups.AddRange(homeGroup, targetGroup, otherGroup);
        db.UserGroupMemberships.AddRange(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                UserGroupId = homeGroup.Id,
            },
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                UserGroupId = targetGroup.Id,
            },
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                UserGroupId = otherGroup.Id,
            }
        );
        db.UserGroupRestrictions.AddRange(
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroup.Id,
                PermissionCode = "crm.opportunities",
                RestrictedFieldsJson = "[\"estimatedAmount\"]",
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = targetGroup.Id,
                PermissionCode = "users",
                RestrictedFieldsJson = "[\"phoneNumber\",\"email\"]",
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = otherGroup.Id,
                PermissionCode = "contacts",
                RestrictedFieldsJson = "[\"nationalId\"]",
            }
        );

        var membership = new TenantMembership
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            MemberTenantId = targetTenantB,
            EffectiveRoleCode = "T_SCRIPE_CRM_MANAGER",
            GrantedAt = DateTime.UtcNow,
            GrantedByUserId = adminId,
        };
        db.TenantMemberships.Add(membership);
        await db.SaveChangesAsync();

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def("crm.opportunities", "read", "CRM", requiredFeature: "CRM.Enabled"),
                Def("users", "view", "Identity", isGloballyAvailable: true),
                Def("contacts", "view", "Contacts", isGloballyAvailable: true)
            ),
        ]);
        var featureChecker = Substitute.For<IFeatureChecker>();
        // Home Tenant A has CRM disabled; Target Tenant B has CRM enabled
        featureChecker
            .IsEnabledAsync(homeTenantA, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(targetTenantB, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var resolver = new TenantMembershipContextResolver(db, featureChecker, catalog);

        // 1. Explicit EffectiveRoleCode on Target Tenant B: target CRM enabled + ONLY Target B group restrictions apply
        var explicitCtx = await resolver.ResolveAsync(adminId, targetTenantB);
        explicitCtx.Should().NotBeNull();
        explicitCtx!
            .Permissions.Should()
            .BeEquivalentTo(["crm.leads.view", "crm.opportunities.read"]);
        explicitCtx.RestrictedFields.Should().NotBeNull();
        explicitCtx.RestrictedFields!.Should().ContainKey("users");
        explicitCtx.RestrictedFields!["users"].Should().BeEquivalentTo(["phoneNumber", "email"]);
        explicitCtx.RestrictedFields!.Should().NotContainKey("contacts");
        explicitCtx.RestrictedFields!.Should().NotContainKey("crm.opportunities");

        // 2. Mirrored mode (EffectiveRoleCode == null): Home A + Target B group restrictions apply, Tenant C excluded
        membership.EffectiveRoleCode = null;
        await db.SaveChangesAsync();
        var mirroredCtx = await resolver.ResolveAsync(adminId, targetTenantB);
        mirroredCtx.Should().NotBeNull();
        mirroredCtx!.RestrictedFields.Should().NotBeNull();
        mirroredCtx.RestrictedFields!["users"].Should().BeEquivalentTo(["phoneNumber", "email"]);
        mirroredCtx
            .RestrictedFields!["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["estimatedAmount"]);
        mirroredCtx.RestrictedFields!.Should().NotContainKey("contacts");

        // 3. Adversarial: SUPER_ADMIN EffectiveRoleCode resolves empty; expired membership resolves null
        membership.EffectiveRoleCode = "SUPER_ADMIN";
        await db.SaveChangesAsync();
        var superCtx = await resolver.ResolveAsync(adminId, targetTenantB);
        superCtx.Should().NotBeNull();
        superCtx!.Permissions.Should().BeEmpty();

        membership.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        (await resolver.ResolveAsync(adminId, targetTenantB)).Should().BeNull();
    }

    [Fact]
    public async Task PatAndMembershipIntersection_DeniesProtectedBypassUnscopedPatAndPlatformOnly()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(true);
        permCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(["tenants.manage"]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def("crm.opportunities", "delete", "CRM", requiredFeature: "CRM.Enabled"),
                Def("tenants", "manage", "Identity", platformOnly: true)
            ),
        ]);

        var httpContext = new DefaultHttpContext();
        httpContext.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId;
        httpContext.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        httpContext.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            ["crm.leads.view", "crm.opportunities.delete", "tenants.manage"],
            StringComparer.OrdinalIgnoreCase
        );

        var handler = new PermissionAuthorizationHandler(permCache, featureChecker, catalog);

        // In pat_scope ∩ EffectivePermissions ∩ live feature -> allowed
        var allowed = CreateAuthContext(
            "crm.leads.view",
            adminId,
            homeTenantId,
            httpContext,
            "crm.leads.view",
            "tenants.manage"
        );
        await ((IAuthorizationHandler)handler).HandleAsync(allowed);
        allowed.HasSucceeded.Should().BeTrue();

        // Missing from pat_scope -> denied even though IsSystemProtectedAdmin == true
        var missingScope = CreateAuthContext(
            "crm.opportunities.delete",
            adminId,
            homeTenantId,
            httpContext,
            "crm.leads.view"
        );
        await ((IAuthorizationHandler)handler).HandleAsync(missingScope);
        missingScope.HasSucceeded.Should().BeFalse();

        // PlatformOnly permission -> denied even when present in both pat_scope and membership
        var platformOnly = CreateAuthContext(
            "tenants.manage",
            adminId,
            homeTenantId,
            httpContext,
            "tenants.manage"
        );
        await ((IAuthorizationHandler)handler).HandleAsync(platformOnly);
        platformOnly.HasSucceeded.Should().BeFalse();

        // Helper confirms protected bypass is always false for PAT + MembershipMode
        var patMembershipUser = Substitute.For<ICurrentUser>();
        patMembershipUser.IsSystemProtectedAdmin.Returns(true);
        patMembershipUser.IsPersonalAccessToken.Returns(true);
        patMembershipUser.IsMembershipContext.Returns(true);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(patMembershipUser).Should().BeFalse();
    }

    private static AuthorizationHandlerContext CreateAuthContext(
        string permission,
        Guid adminId,
        Guid? claimTenantId,
        HttpContext httpContext,
        params string[] patScopes
    )
    {
        var claims = new List<Claim>
        {
            new("principal_type", "user"),
            new("admin", "true"),
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
            new("auth_method", "pat"),
        };
        if (claimTenantId.HasValue)
            claims.Add(new("tenantId", claimTenantId.Value.ToString()));
        foreach (var scope in patScopes)
            claims.Add(new("pat_scope", scope));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        httpContext.User = principal;
        return new AuthorizationHandlerContext(
            [new PermissionRequiredAttribute(permission)],
            principal,
            httpContext
        );
    }
}
