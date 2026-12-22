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

        var admin = new global::Identity.Domain.Entities.User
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
                new UserRole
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

        var admin = new global::Identity.Domain.Entities.User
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
                new UserRole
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

        var admin = new global::Identity.Domain.Entities.User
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
                new UserRole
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

        var admin = new global::Identity.Domain.Entities.User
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
                new UserRole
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

        var platformAdmin = new global::Identity.Domain.Entities.User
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
                new UserRole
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

    [Fact]
    public void ExtractTokenData_RolePriorityZeroIsHighest_SelectsLowestNumericPriorityForTenantAndHierarchy()
    {
        var tenantLowPriority = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "LOW",
            Name = "Low Tenant",
            HierarchyPath = "/root/low/",
            TenantPermissions = [],
        };
        var tenantHighPriority = new Tenant
        {
            Id = _tenantId,
            Code = "HIGH",
            Name = "High Tenant",
            HierarchyPath = "/root/high/",
            TenantPermissions = [],
        };

        var lowRole = CreateRoleWithPermissions(Guid.NewGuid(), tenantLowPriority.Id);
        lowRole.Code = "ROLE_LOW";
        lowRole.Priority = 10;

        var highRole = CreateRoleWithPermissions(Guid.NewGuid(), tenantHighPriority.Id);
        highRole.Code = "ROLE_HIGH";
        highRole.Priority = 0;

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "priority_admin",
            TenantId = tenantLowPriority.Id,
            IsActive = true,
            IsDeleted = false,
            Tenant = tenantHighPriority,
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantLowPriority.Id,
                    Tenant = tenantLowPriority,
                    RoleId = lowRole.Id,
                    Role = lowRole,
                    InheritToChildren = true,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantHighPriority.Id,
                    Tenant = tenantHighPriority,
                    RoleId = highRole.Id,
                    Role = highRole,
                    InheritToChildren = true,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result.TenantId.Should().Be(tenantHighPriority.Id);
        result.HierarchyPath.Should().Be("/root/high/");
    }

    [Fact]
    public void ExtractTokenData_MultiRoleFls_IntersectsSameResourceUnionsWithinRoleAndPreservesOtherResources()
    {
        var oppView = CreatePermission(Guid.NewGuid(), "crm.opportunities", "view");
        var oppExport = CreatePermission(Guid.NewGuid(), "crm.opportunities", "export");
        var hrView = CreatePermission(Guid.NewGuid(), "hr.employees", "view");

        var repRole = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, oppView, oppExport);
        repRole.RolePermissions.First(rp => rp.PermissionId == oppView.Id).RestrictedFieldsJson =
            """["margin","cost","discount"]""";
        repRole.RolePermissions.First(rp => rp.PermissionId == oppExport.Id).RestrictedFieldsJson =
            """["secretNotes"]""";

        var leadManagerRole = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, oppView, hrView);
        leadManagerRole
            .RolePermissions.First(rp => rp.PermissionId == oppView.Id)
            .RestrictedFieldsJson = """["cost","secretNotes","extraRestricted"]""";
        leadManagerRole
            .RolePermissions.First(rp => rp.PermissionId == hrView.Id)
            .RestrictedFieldsJson = """["salary"]""";

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "multi_role_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Club",
                Code = "CLUB",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = oppView.Id,
                        Permission = oppView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = oppExport.Id,
                        Permission = oppExport,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = hrView.Id,
                        Permission = hrView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = repRole.Id,
                    Role = repRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = leadManagerRole.Id,
                    Role = leadManagerRole,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        // Within repRole: {margin, cost, discount, secretNotes}; in managerRole: {cost, secretNotes, extraRestricted}
        // Cross-role intersection on crm.opportunities = {cost, secretNotes}.
        result.RestrictedFields.Should().ContainKey("crm.opportunities");
        result
            .RestrictedFields["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["cost", "secretNotes"]);

        // hr.employees held only by managerRole keeps its full restriction set.
        result.RestrictedFields.Should().ContainKey("hr.employees");
        result.RestrictedFields["hr.employees"].Should().BeEquivalentTo(["salary"]);
    }

    [Fact]
    public void ExtractTokenData_MultiRoleFls_WriteOnlyRoleDoesNotWashOutReadRoleAndGroupRestrictionsUnionOnTop()
    {
        var oppView = CreatePermission(Guid.NewGuid(), "crm.opportunities", "view");
        var oppCreate = CreatePermission(Guid.NewGuid(), "crm.opportunities", "create");
        var adminsView = CreatePermission(Guid.NewGuid(), "admins", "view");

        var viewerRole = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, oppView, adminsView);
        viewerRole.RolePermissions.First(rp => rp.PermissionId == oppView.Id).RestrictedFieldsJson =
            """["margin","cost"]""";
        viewerRole
            .RolePermissions.First(rp => rp.PermissionId == adminsView.Id)
            .RestrictedFieldsJson = null;

        // Write-only role grants crm.opportunities.create with no FLS; must not strip viewer's read restrictions.
        var writerRole = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, oppCreate);

        // Inactive role with null FLS must also be ignored completely.
        var inactiveUnrestrictedRole = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            oppView,
            adminsView
        );
        inactiveUnrestrictedRole.IsActive = false;

        // Unentitled permission in role must be excluded from FLS and scopes.
        var unentitledPerm = CreatePermission(Guid.NewGuid(), "finance.payments", "view");
        var roleWithUnentitled = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            unentitledPerm
        );
        var unentitledRp = roleWithUnentitled.RolePermissions.First();
        unentitledRp.ScopeOverride = "all_tenants";
        unentitledRp.RestrictedFieldsJson = """["bankAccount"]""";

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "restricted_group_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Club",
                Code = "CLUB",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = oppView.Id,
                        Permission = oppView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = oppCreate.Id,
                        Permission = oppCreate,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = adminsView.Id,
                        Permission = adminsView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = viewerRole.Id,
                    Role = viewerRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = writerRole.Id,
                    Role = writerRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = inactiveUnrestrictedRole.Id,
                    Role = inactiveUnrestrictedRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = roleWithUnentitled.Id,
                    Role = roleWithUnentitled,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
            GroupRestrictions =
            [
                ("crm.opportunities.export", """["discountPercent"]"""),
                ("admins", """["salary","ssn"]"""),
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result
            .RestrictedFields["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["margin", "cost", "discountPercent"]);
        result.RestrictedFields["admins"].Should().BeEquivalentTo(["salary", "ssn"]);
        result.RestrictedFields.Should().NotContainKey("finance.payments");
        result.PermissionScopes.Should().NotContainKey("finance.payments.view");
        result.Roles.Should().NotContain(inactiveUnrestrictedRole.Code);
    }

    [Fact]
    public void ExtractTokenData_MultiRoleFls_PrefersViewSelfAndExportPdfReadRolesOverWriteOnlyRole()
    {
        var tenantsViewSelf = CreatePermission(Guid.NewGuid(), "tenants", "view_self");
        var tenantsUpdate = CreatePermission(Guid.NewGuid(), "tenants", "update");
        var reportsExportPdf = CreatePermission(Guid.NewGuid(), "crm.reports", "export_pdf");
        var reportsUpdate = CreatePermission(Guid.NewGuid(), "crm.reports", "update");

        var selfViewerRole = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            tenantsViewSelf,
            reportsExportPdf
        );
        selfViewerRole
            .RolePermissions.First(rp => rp.PermissionId == tenantsViewSelf.Id)
            .RestrictedFieldsJson = """["taxId"]""";
        selfViewerRole
            .RolePermissions.First(rp => rp.PermissionId == reportsExportPdf.Id)
            .RestrictedFieldsJson = """["internalNotes"]""";

        var writeOnlyRole = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            tenantsUpdate,
            reportsUpdate
        );

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "view_self_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Club",
                Code = "CLUB",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = tenantsViewSelf.Id,
                        Permission = tenantsViewSelf,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = tenantsUpdate.Id,
                        Permission = tenantsUpdate,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = reportsExportPdf.Id,
                        Permission = reportsExportPdf,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = reportsUpdate.Id,
                        Permission = reportsUpdate,
                        IsActive = true,
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = selfViewerRole.Id,
                    Role = selfViewerRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = writeOnlyRole.Id,
                    Role = writeOnlyRole,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        result.RestrictedFields["tenants"].Should().BeEquivalentTo(["taxId"]);
        result.RestrictedFields["crm.reports"].Should().BeEquivalentTo(["internalNotes"]);
    }

    [Fact]
    public void ExtractTokenData_MultiRoleScope_UnrestrictedNullRoleBeatsOwnScope()
    {
        var leadsView = CreatePermission(Guid.NewGuid(), "crm.leads", "view");
        var dealsView = CreatePermission(Guid.NewGuid(), "crm.opportunities", "view");

        var sdrRole = CreateRoleWithPermissions(Guid.NewGuid(), _tenantId, leadsView, dealsView);
        sdrRole.RolePermissions.First(rp => rp.PermissionId == leadsView.Id).ScopeOverride = "own";
        sdrRole.RolePermissions.First(rp => rp.PermissionId == dealsView.Id).ScopeOverride = "own";

        var managerRole = CreateRoleWithPermissions(
            Guid.NewGuid(),
            _tenantId,
            leadsView,
            dealsView
        );
        managerRole.RolePermissions.First(rp => rp.PermissionId == leadsView.Id).ScopeOverride =
            null;
        managerRole.RolePermissions.First(rp => rp.PermissionId == dealsView.Id).ScopeOverride =
            "hierarchy";

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "multi_scope_admin",
            TenantId = _tenantId,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Club",
                Code = "CLUB",
                TenantPermissions =
                [
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = leadsView.Id,
                        Permission = leadsView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        PermissionId = dealsView.Id,
                        Permission = dealsView,
                        IsActive = true,
                        IsDeleted = false,
                    },
                ],
            },
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = sdrRole.Id,
                    Role = sdrRole,
                    IsActive = true,
                    IsDeleted = false,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    RoleId = managerRole.Id,
                    Role = managerRole,
                    IsActive = true,
                    IsDeleted = false,
                },
            ],
        };

        var result = _sut.ExtractTokenData(admin);

        // Null ScopeOverride (own_tenant rank 2) beats "own" (rank 1) so no "own" clamp persists.
        result.PermissionScopes.Should().NotContainKey("crm.leads.view");
        result.PermissionScopes["crm.opportunities.view"].Should().Be("hierarchy");
    }
}
