using AstraFlow.Assertions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Services;
using Xunit;

namespace Identity.Application.Tests;

public sealed class AdminSecurityServiceTests
{
    private readonly AdminSecurityService _sut = new();
    private readonly Guid _tenantId = Guid.NewGuid();

    private static Permission CreatePermission(
        Guid id,
        string resource,
        string action,
        bool platformOnly = false
    ) =>
        new()
        {
            Id = id,
            Resource = resource,
            Action = action,
            PlatformOnly = platformOnly,
            IsDeleted = false,
        };

    private static Role CreateRoleWithPermissions(
        Guid roleId,
        Guid tenantId,
        params Permission[] permissions
    )
    {
        var role = new Role
        {
            Id = roleId,
            Code = $"ROLE_{roleId:N}",
            NameEn = "Test Role",
            NameAr = "Test Role",
            TenantId = tenantId,
            Priority = 10,
            IsActive = true,
            IsDeleted = false,
        };

        role.RolePermissions = permissions
            .Select(p => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = p.Id,
                Role = role,
                Permission = p,
                IsDeleted = false,
            })
            .ToList();

        return role;
    }

    [Fact]
    public void ExtractTokenData_WhenTenantAdminHasEmptyTenantPermissions_FailsClosedWithZeroPermissions()
    {
        var perm1 = CreatePermission(Guid.NewGuid(), "tenants", "view_self");
        var perm2 = CreatePermission(Guid.NewGuid(), "venue", "view");
        var role = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, perm1, perm2);

        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "tenant_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Test Tenant",
                Code = "TEST",
                TenantPermissions = [], // Tenant capability pool is empty (no active entitlements)
            },
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result
            .Permissions.Should()
            .BeEmpty("tenant capability pool is empty so effective permissions must fail closed");
    }

    [Fact]
    public void ExtractTokenData_WhenTenantAdminHasNullTenantPermissions_FailsClosedWithZeroPermissions()
    {
        var perm1 = CreatePermission(Guid.NewGuid(), "tenants", "view_self");
        var role = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, perm1);

        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "tenant_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Test Tenant",
                Code = "TEST",
                TenantPermissions = null!, // Navigation property not loaded
            },
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result
            .Permissions.Should()
            .BeEmpty(
                "tenant permissions are null/unloaded so effective permissions must fail closed"
            );
    }

    [Fact]
    public void ExtractTokenData_WhenTenantAdminRoleHasRevokedOrUnentitledPermission_FiltersItOut()
    {
        var entitledPerm = CreatePermission(Guid.NewGuid(), "tenants", "view_self");
        var unentitledPerm = CreatePermission(Guid.NewGuid(), "venue", "manage");
        var role = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            entitledPerm,
            unentitledPerm
        );

        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "tenant_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Test Tenant",
                Code = "TEST",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = entitledPerm.Id,
                        IsActive = true,
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result.Permissions.Should().ContainSingle().Which.Should().Be("tenants.view_self");
        result.Permissions.Should().NotContain("venue.manage");
    }

    [Fact]
    public void ExtractTokenData_WhenTenantPermissionIsSoftDeletedOrInactive_FiltersItOut()
    {
        var activePerm = CreatePermission(Guid.NewGuid(), "tenants", "view_self");
        var deletedPerm = CreatePermission(Guid.NewGuid(), "crm", "view");
        var inactivePerm = CreatePermission(Guid.NewGuid(), "billing", "view");
        var role = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            activePerm,
            deletedPerm,
            inactivePerm
        );

        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "tenant_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Test Tenant",
                Code = "TEST",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = activePerm.Id,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = deletedPerm.Id,
                        IsActive = true,
                        IsDeleted = true, // Soft-deleted
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = inactivePerm.Id,
                        IsActive = false, // Inactive
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result.Permissions.Should().ContainSingle().Which.Should().Be("tenants.view_self");
        result.Permissions.Should().NotContain("crm.view");
        result.Permissions.Should().NotContain("billing.view");
    }

    [Fact]
    public void ExtractTokenData_WhenSystemProtectedPlatformAdmin_BypassesTenantIntersection_RetainsAllRolePermissions()
    {
        var perm1 = CreatePermission(Guid.NewGuid(), "tenants", "create");
        var perm2 = CreatePermission(Guid.NewGuid(), "system", "configure");
        var role = CreateRoleWithPermissions(Guid.NewGuid(), Guid.Empty, perm1, perm2);

        var platformAdmin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "superadmin",
            TenantId = null,
            IsSuperAdmin = true,
            IsProtected = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = null,
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    RoleId = role.Id,
                    Role = role,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(platformAdmin);

        result.IsSystemProtectedAdmin.Should().BeTrue();
        result.Permissions.Should().BeEquivalentTo(["tenants.create", "system.configure"]);
    }
}
