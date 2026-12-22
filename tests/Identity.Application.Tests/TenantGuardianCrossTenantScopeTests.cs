using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests verifying <see cref="TenantGuardianService"/> resolves tenant roles and administrators
/// across global tenant query filters when invoked by Platform Root Super Administrators (<c>CurrentTenantId == null</c>)
/// while preserving soft-delete exclusions and all protected-role / last-super-admin invariants.
/// </summary>
public sealed class TenantGuardianCrossTenantScopeTests
{
    private static (
        SqlServerIdentityDbContext Db,
        TenantGuardianService Guardian
    ) CreatePlatformRootGuardian()
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var platformUser = Substitute.For<ICurrentUser>();
        platformUser.IsAuthenticated.Returns(true);
        platformUser.IsSuperAdmin.Returns(true);
        platformUser.TenantId.Returns((Guid?)null);

        var db = new SqlServerIdentityDbContext(options, new DatabaseOptions(), platformUser);
        var guardian = new TenantGuardianService(
            db,
            NullLogger<TenantGuardianService>.Instance,
            Substitute.For<IAuditService>()
        );
        return (db, guardian);
    }

    [Fact]
    public async Task PlatformSuperAdmin_ValidatesMutableTenantRolesAcrossTenantQueryFilter_AndRejectsSoftDeletedRoles()
    {
        var (db, guardian) = CreatePlatformRootGuardian();
        await using var _ = db;

        var tenantId = Guid.NewGuid();
        var mutableRoleId = Guid.NewGuid();
        var deletedRoleId = Guid.NewGuid();

        db.Roles.AddRange(
            new Role
            {
                Id = mutableRoleId,
                TenantId = tenantId,
                Code = "FINANCE_ANALYST",
                NameEn = "Finance Analyst",
                NameAr = "محلل مالي",
                IsDeletable = true,
                IsPermissionLocked = false,
                IsTenantSuperAdmin = false,
                IsDefaultRole = false,
            },
            new Role
            {
                Id = deletedRoleId,
                TenantId = tenantId,
                Code = "DELETED_ROLE",
                NameEn = "Deleted Role",
                NameAr = "دور محذوف",
                IsDeletable = true,
                IsDeleted = true,
            }
        );
        await db.SaveChangesAsync();

        // Confirm BaseDbContext global tenant filter hides tenant-owned roles when CurrentTenantId == null
        var filteredLookup = await db.Roles.FirstOrDefaultAsync(r => r.Id == mutableRoleId);
        filteredLookup.Should().BeNull();

        (await guardian.ValidateRolePermissionChange(mutableRoleId)).IsSuccess.Should().BeTrue();
        (await guardian.ValidateRoleDeletion(mutableRoleId)).IsSuccess.Should().BeTrue();

        var deletedPermResult = await guardian.ValidateRolePermissionChange(deletedRoleId);
        deletedPermResult.IsFailure.Should().BeTrue();
        deletedPermResult.Error.Code.Should().Be("GUARDIAN_ROLE_NOT_FOUND");

        var deletedDelResult = await guardian.ValidateRoleDeletion(deletedRoleId);
        deletedDelResult.IsFailure.Should().BeTrue();
        deletedDelResult.Error.Code.Should().Be("GUARDIAN_ROLE_NOT_FOUND");
    }

    [Fact]
    public async Task PlatformSuperAdmin_EnforcesLockedNonDeletableSuperAdminAndDefaultRoleGuardsForTenantRoles()
    {
        var (db, guardian) = CreatePlatformRootGuardian();
        await using var _ = db;

        var tenantId = Guid.NewGuid();
        var lockedRoleId = Guid.NewGuid();
        var nonDeletableRoleId = Guid.NewGuid();
        var superAdminRoleId = Guid.NewGuid();
        var defaultRoleId = Guid.NewGuid();

        db.Roles.AddRange(
            new Role
            {
                Id = lockedRoleId,
                TenantId = tenantId,
                Code = "LOCKED",
                NameEn = "Locked Role",
                NameAr = "Locked Role",
                IsPermissionLocked = true,
                IsDeletable = true,
            },
            new Role
            {
                Id = nonDeletableRoleId,
                TenantId = tenantId,
                Code = "SYSTEM_MANAGED",
                NameEn = "Managed Role",
                NameAr = "Managed Role",
                IsDeletable = false,
            },
            new Role
            {
                Id = superAdminRoleId,
                TenantId = tenantId,
                Code = "TENANT_SUPER_ADMIN",
                NameEn = "Super Admin",
                NameAr = "Super Admin",
                IsDeletable = true,
                IsTenantSuperAdmin = true,
            },
            new Role
            {
                Id = defaultRoleId,
                TenantId = tenantId,
                Code = "DEFAULT_MEMBER",
                NameEn = "Default Role",
                NameAr = "Default Role",
                IsDeletable = true,
                IsDefaultRole = true,
            }
        );
        await db.SaveChangesAsync();

        var lockResult = await guardian.ValidateRolePermissionChange(lockedRoleId);
        lockResult.IsFailure.Should().BeTrue();
        lockResult.Error.Code.Should().Be("GUARDIAN_LOCKED_ROLE");
        lockResult.Error.Type.Should().Be(ErrorType.Forbidden);

        var nonDeletableResult = await guardian.ValidateRoleDeletion(nonDeletableRoleId);
        nonDeletableResult.IsFailure.Should().BeTrue();
        nonDeletableResult.Error.Code.Should().Be("GUARDIAN_PROTECTED_ROLE");

        var superAdminResult = await guardian.ValidateRoleDeletion(superAdminRoleId);
        superAdminResult.IsFailure.Should().BeTrue();
        superAdminResult.Error.Code.Should().Be("GUARDIAN_SUPERADMIN_ROLE");

        var defaultRoleResult = await guardian.ValidateRoleDeletion(defaultRoleId);
        defaultRoleResult.IsFailure.Should().BeTrue();
        defaultRoleResult.Error.Code.Should().Be("GUARDIAN_DEFAULT_ROLE");
    }

    [Fact]
    public async Task PlatformSuperAdmin_ValidatesTenantAdmins_AndBlocksProtectedAndLastSuperAdminMutations()
    {
        var (db, guardian) = CreatePlatformRootGuardian();
        await using var _ = db;

        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var regularAdminId = Guid.NewGuid();
        var protectedAdminId = Guid.NewGuid();
        var lastSuperAdminId = Guid.NewGuid();
        var activeSuperRoleId = Guid.NewGuid();
        var deletedSuperRoleId = Guid.NewGuid();

        var activeSuperRole = new Role
        {
            Id = activeSuperRoleId,
            TenantId = tenantId,
            Code = "SA_ACTIVE",
            NameEn = "Super Admin",
            NameAr = "Super Admin",
            IsTenantSuperAdmin = true,
        };
        var deletedSuperRole = new Role
        {
            Id = deletedSuperRoleId,
            TenantId = tenantId,
            Code = "SA_DELETED",
            NameEn = "Deleted Super Admin",
            NameAr = "Deleted Super Admin",
            IsTenantSuperAdmin = true,
            IsDeleted = true,
        };

        var lastSuperAdmin = new global::Identity.Domain.Entities.User
        {
            Id = lastSuperAdminId,
            TenantId = tenantId,
            Username = "tenant_owner",
            Email = "owner@tenant.test",
            PasswordHash = "hash",
            IsLastSuperAdminInTenant = true,
        };
        lastSuperAdmin.AdminRoles.Add(
            new UserRole
            {
                AdminId = lastSuperAdminId,
                RoleId = activeSuperRoleId,
                Role = activeSuperRole,
            }
        );
        lastSuperAdmin.AdminRoles.Add(
            new UserRole
            {
                AdminId = lastSuperAdminId,
                RoleId = deletedSuperRoleId,
                Role = deletedSuperRole,
            }
        );

        db.Roles.AddRange(activeSuperRole, deletedSuperRole);
        db.Users.AddRange(
            new global::Identity.Domain.Entities.User
            {
                Id = regularAdminId,
                TenantId = tenantId,
                Username = "regular_admin",
                Email = "regular@tenant.test",
                PasswordHash = "hash",
            },
            new global::Identity.Domain.Entities.User
            {
                Id = protectedAdminId,
                TenantId = tenantId,
                Username = "protected_admin",
                Email = "protected@tenant.test",
                PasswordHash = "hash",
                IsProtected = true,
            },
            lastSuperAdmin
        );
        await db.SaveChangesAsync();

        (await guardian.ValidateAdminDeletion(regularAdminId)).IsSuccess.Should().BeTrue();
        (await guardian.ValidateAdminTransfer(regularAdminId, otherTenantId))
            .IsSuccess.Should()
            .BeTrue();
        (await guardian.ValidateAdminDeactivation(regularAdminId)).IsSuccess.Should().BeTrue();

        (await guardian.ValidateAdminDeletion(protectedAdminId))
            .Error.Code.Should()
            .Be("GUARDIAN_PROTECTED_ADMIN");
        (await guardian.ValidateAdminTransfer(protectedAdminId, otherTenantId))
            .Error.Code.Should()
            .Be("GUARDIAN_PROTECTED_ADMIN");

        (await guardian.ValidateAdminDeletion(lastSuperAdminId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERADMIN");
        (await guardian.ValidateAdminTransfer(lastSuperAdminId, otherTenantId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERADMIN");
        (await guardian.ValidateAdminDeactivation(lastSuperAdminId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERADMIN");

        // Soft-deleted second super-admin role must NOT satisfy HasOtherSuperAdminRole
        var roleRemoval = await guardian.ValidateAdminRoleRemoval(
            lastSuperAdminId,
            activeSuperRoleId
        );
        roleRemoval.IsFailure.Should().BeTrue();
        roleRemoval.Error.Code.Should().Be("GUARDIAN_LAST_SUPERADMIN");
    }
}
