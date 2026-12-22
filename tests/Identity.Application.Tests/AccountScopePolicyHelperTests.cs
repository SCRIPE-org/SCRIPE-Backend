using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests for <see cref="AccountScopePolicyHelper"/> covering multi-segment dotted resource
/// normalization on <c>admin.GroupRestrictions</c> and <c>IsSystemProtectedAdmin</c> context exclusions.
/// </summary>
public sealed class AccountScopePolicyHelperTests
{
    [Fact]
    public async Task ResolveCallerCapabilitiesAsync_MultiSegmentGroupRestrictionKeys_DoNotTruncateAtFirstDot()
    {
        var tenantId = Guid.NewGuid();
        var permOppRead = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.opportunities",
            Action = "read",
            NameEn = "Read Opportunities",
        };
        var permLeadsRead = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "read",
            NameEn = "Read Leads",
        };
        var permCfValues = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "custom-fields.values",
            Action = "view",
            NameEn = "View Custom Field Values",
        };
        var permCfDefs = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "custom-fields",
            Action = "read",
            NameEn = "Read Custom Fields",
        };
        var permInvView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "finance.invoices",
            Action = "view",
            NameEn = "View Invoices",
        };
        var permPayView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "finance.payments",
            Action = "view",
            NameEn = "View Payments",
        };

        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "CRM_MANAGER",
            IsActive = true,
            RolePermissions =
            [
                new RolePermission { PermissionId = permOppRead.Id, Permission = permOppRead },
                new RolePermission { PermissionId = permLeadsRead.Id, Permission = permLeadsRead },
                new RolePermission { PermissionId = permCfValues.Id, Permission = permCfValues },
                new RolePermission { PermissionId = permCfDefs.Id, Permission = permCfDefs },
                new RolePermission { PermissionId = permInvView.Id, Permission = permInvView },
                new RolePermission { PermissionId = permPayView.Id, Permission = permPayView },
            ],
        };

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "crm_mgr",
            Email = "mgr@example.test",
            PasswordHash = "x",
            AdminRoles =
            [
                new UserRole
                {
                    IsActive = true,
                    RoleId = role.Id,
                    Role = role,
                },
            ],
            GroupRestrictions =
            [
                ("crm.opportunities.read", "[\"estimatedAmount\"]"),
                ("custom-fields.values", "[\"secretValue\"]"),
                ("finance.invoices.view", "[\"totalAmount\"]"),
            ],
        };

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        // Simulate empty/stale live RestrictedFields cache: group restrictions alone must exclude.
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(
                new List<Permission>
                {
                    permOppRead,
                    permLeadsRead,
                    permCfValues,
                    permCfDefs,
                    permInvView,
                    permPayView,
                }
            );
        permRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new List<string>());

        var context = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            admin,
            currentUser,
            permRepo,
            tenantPermissionRepository: null,
            CancellationToken.None
        );

        context.EffectivePermissions.Should().NotContain("crm.opportunities.read");
        context.EffectivePermissions.Should().NotContain("custom-fields.values.view");
        context.EffectivePermissions.Should().NotContain("finance.invoices.view");

        context.EffectivePermissions.Should().Contain("crm.leads.read");
        context.EffectivePermissions.Should().Contain("custom-fields.read");
        context.EffectivePermissions.Should().Contain("finance.payments.view");
    }

    [Fact]
    public void IsSystemProtectedAdmin_RejectsMembershipAndPersonalAccessTokenContexts()
    {
        var nativeProtected = Substitute.For<ICurrentUser>();
        nativeProtected.IsSystemProtectedAdmin.Returns(true);
        nativeProtected.IsMembershipContext.Returns(false);
        nativeProtected.IsPersonalAccessToken.Returns(false);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(nativeProtected).Should().BeTrue();

        var membership = Substitute.For<ICurrentUser>();
        membership.IsSystemProtectedAdmin.Returns(true);
        membership.IsMembershipContext.Returns(true);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(membership).Should().BeFalse();

        var pat = Substitute.For<ICurrentUser>();
        pat.IsSystemProtectedAdmin.Returns(true);
        pat.IsPersonalAccessToken.Returns(true);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(pat).Should().BeFalse();
    }
}
