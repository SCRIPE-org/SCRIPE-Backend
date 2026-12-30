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
/// Regression tests verifying <see cref="TenantGuardianService"/> resolves tenant roles and operators
/// across global tenant query filters when invoked by Platform Root Super Users (<c>CurrentTenantId == null</c>)
/// while preserving soft-delete exclusions and all protected-role / last-super-user invariants.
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
        platformUser.IsSuperUser.Returns(true);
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
    public async Task PlatformSuperUser_ValidatesMutableTenantRolesAcrossTenantQueryFilter_AndRejectsSoftDeletedRoles()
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
                IsTenantSuperUser = false,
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
    public async Task PlatformSuperUser_EnforcesLockedNonDeletableSuperUserAndDefaultRoleGuardsForTenantRoles()
    {
        var (db, guardian) = CreatePlatformRootGuardian();
        await using var _ = db;

        var tenantId = Guid.NewGuid();
        var lockedRoleId = Guid.NewGuid();
        var nonDeletableRoleId = Guid.NewGuid();
        var superUserRoleId = Guid.NewGuid();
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
                Id = superUserRoleId,
                TenantId = tenantId,
                Code = "TENANT_SUPER_USER",
                NameEn = "Super User",
                NameAr = "Super User",
                IsDeletable = true,
                IsTenantSuperUser = true,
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

        var superUserResult = await guardian.ValidateRoleDeletion(superUserRoleId);
        superUserResult.IsFailure.Should().BeTrue();
        superUserResult.Error.Code.Should().Be("GUARDIAN_SUPERUSER_ROLE");

        var defaultRoleResult = await guardian.ValidateRoleDeletion(defaultRoleId);
        defaultRoleResult.IsFailure.Should().BeTrue();
        defaultRoleResult.Error.Code.Should().Be("GUARDIAN_DEFAULT_ROLE");
    }

    [Fact]
    public async Task PlatformSuperUser_ValidatesTenantUsers_AndBlocksProtectedAndLastSuperUserMutations()
    {
        var (db, guardian) = CreatePlatformRootGuardian();
        await using var _ = db;

        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var regularUserId = Guid.NewGuid();
        var protectedUserId = Guid.NewGuid();
        var lastSuperUserId = Guid.NewGuid();
        var activeSuperRoleId = Guid.NewGuid();
        var deletedSuperRoleId = Guid.NewGuid();

        var activeSuperRole = new Role
        {
            Id = activeSuperRoleId,
            TenantId = tenantId,
            Code = "SA_ACTIVE",
            NameEn = "Super User",
            NameAr = "Super User",
            IsTenantSuperUser = true,
        };
        var deletedSuperRole = new Role
        {
            Id = deletedSuperRoleId,
            TenantId = tenantId,
            Code = "SA_DELETED",
            NameEn = "Deleted Super User",
            NameAr = "Deleted Super User",
            IsTenantSuperUser = true,
            IsDeleted = true,
        };

        var lastSuperUser = new global::Identity.Domain.Entities.User
        {
            Id = lastSuperUserId,
            TenantId = tenantId,
            Username = "tenant_owner",
            Email = "owner@tenant.test",
            PasswordHash = "hash",
            IsLastSuperUserInTenant = true,
        };
        lastSuperUser.UserRoles.Add(
            new UserRole
            {
                UserId = lastSuperUserId,
                RoleId = activeSuperRoleId,
                Role = activeSuperRole,
            }
        );
        lastSuperUser.UserRoles.Add(
            new UserRole
            {
                UserId = lastSuperUserId,
                RoleId = deletedSuperRoleId,
                Role = deletedSuperRole,
            }
        );

        db.Roles.AddRange(activeSuperRole, deletedSuperRole);
        db.Users.AddRange(
            new global::Identity.Domain.Entities.User
            {
                Id = regularUserId,
                TenantId = tenantId,
                Username = "regular_admin",
                Email = "regular@tenant.test",
                PasswordHash = "hash",
            },
            new global::Identity.Domain.Entities.User
            {
                Id = protectedUserId,
                TenantId = tenantId,
                Username = "protected_admin",
                Email = "protected@tenant.test",
                PasswordHash = "hash",
                IsProtected = true,
            },
            lastSuperUser
        );
        await db.SaveChangesAsync();

        (await guardian.ValidateUserDeletion(regularUserId)).IsSuccess.Should().BeTrue();
        (await guardian.ValidateUserTransfer(regularUserId, otherTenantId))
            .IsSuccess.Should()
            .BeTrue();
        (await guardian.ValidateUserDeactivation(regularUserId)).IsSuccess.Should().BeTrue();

        (await guardian.ValidateUserDeletion(protectedUserId))
            .Error.Code.Should()
            .Be("GUARDIAN_PROTECTED_USER");
        (await guardian.ValidateUserTransfer(protectedUserId, otherTenantId))
            .Error.Code.Should()
            .Be("GUARDIAN_PROTECTED_USER");

        (await guardian.ValidateUserDeletion(lastSuperUserId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERUSER");
        (await guardian.ValidateUserTransfer(lastSuperUserId, otherTenantId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERUSER");
        (await guardian.ValidateUserDeactivation(lastSuperUserId))
            .Error.Code.Should()
            .Be("GUARDIAN_LAST_SUPERUSER");

        // Soft-deleted second super-user role must NOT satisfy HasOtherSuperUserRole
        var roleRemoval = await guardian.ValidateUserRoleRemoval(
            lastSuperUserId,
            activeSuperRoleId
        );
        roleRemoval.IsFailure.Should().BeTrue();
        roleRemoval.Error.Code.Should().Be("GUARDIAN_LAST_SUPERUSER");
    }
}
