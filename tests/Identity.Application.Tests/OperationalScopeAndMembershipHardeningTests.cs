using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityContext;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies tenant-membership privilege/FLS boundaries in <see cref="TenantMembershipContextResolver"/>
/// and target ownership, anti-self-grant, caller scope-ceiling, protected-admin eligibility, and
/// cache-stamp invalidation in <see cref="GrantOperationalScopeCommandHandler"/> and
/// <see cref="RevokeOperationalScopeCommandHandler"/>.
/// </summary>
public sealed class OperationalScopeAndMembershipHardeningTests
{
    [Fact]
    public async Task MembershipResolver_StripsTenantSuperAdminRoleAndPreservesHomeGroupFls()
    {
        var homeTenantId = Guid.NewGuid();
        var memberTenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var permViewId = Guid.NewGuid();
        var permDeleteId = Guid.NewGuid();
        var tenantSuperRoleId = Guid.NewGuid();
        var normalRoleId = Guid.NewGuid();
        var homeGroupId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new SqlServerIdentityDbContext(options, new DatabaseOptions());

        db.Tenants.AddRange(
            new Tenant
            {
                Id = homeTenantId,
                Name = "Home",
                Code = "HOME",
                IsActive = true,
            },
            new Tenant
            {
                Id = memberTenantId,
                Name = "Member",
                Code = "MEMB",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                TenantId = homeTenantId,
                Username = "cross-tenant-op",
                Email = "op@example.com",
                PasswordHash = "hash",
                IsActive = true,
            }
        );
        db.Permissions.AddRange(
            new Permission
            {
                Id = permViewId,
                Resource = "employees",
                Action = "view",
                IsActive = true,
            },
            new Permission
            {
                Id = permDeleteId,
                Resource = "employees",
                Action = "delete",
                IsActive = true,
            }
        );
        db.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = memberTenantId,
                PermissionId = permViewId,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = memberTenantId,
                PermissionId = permDeleteId,
                IsActive = true,
            }
        );
        db.Roles.AddRange(
            new Role
            {
                Id = tenantSuperRoleId,
                TenantId = homeTenantId,
                Code = "CUSTOM_CLUB_OWNER",
                NameEn = "Club Owner",
                NameAr = "مالك",
                IsTenantSuperAdmin = true,
                IsActive = true,
            },
            new Role
            {
                Id = normalRoleId,
                TenantId = homeTenantId,
                Code = "HR_VIEWER",
                NameEn = "HR Viewer",
                NameAr = "عارض",
                IsTenantSuperAdmin = false,
                IsActive = true,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = tenantSuperRoleId,
                PermissionId = permDeleteId,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = normalRoleId,
                PermissionId = permViewId,
            }
        );
        db.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = tenantSuperRoleId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = normalRoleId,
                IsActive = true,
            }
        );
        db.UserGroups.Add(
            new UserGroup
            {
                Id = homeGroupId,
                TenantId = homeTenantId,
                Code = "HOME_FLS_RESTRICTED",
                NameEn = "Home FLS",
                NameAr = "تقييد",
                IsActive = true,
            }
        );
        db.AdminUserGroups.Add(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = homeGroupId,
            }
        );
        db.UserGroupRestrictions.Add(
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroupId,
                PermissionCode = "employees.view",
                RestrictedFieldsJson = "[\"salary\",\"nationalId\"]",
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = memberTenantId,
                EffectiveRoleCode = null,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var ctx = await resolver.ResolveAsync(adminId, memberTenantId);

        ctx.Should().NotBeNull();
        var resolvedCtx = ctx!;
        resolvedCtx.Roles.Should().NotContain("CUSTOM_CLUB_OWNER");
        resolvedCtx.Permissions.Should().NotContain("employees.delete");
        resolvedCtx.Permissions.Should().Contain("employees.view");
        resolvedCtx.RestrictedFields.Should().ContainKey("employees");
        resolvedCtx.RestrictedFields["employees"].Should().Contain("salary");
        resolvedCtx.RestrictedFields["employees"].Should().Contain("nationalId");
    }

    [Fact]
    public async Task GrantOperationalScope_BlocksNonSuperAdminSelfGrantAndForeignTargetsAndCeilingViolations()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        var foreignSiteId = Guid.NewGuid();
        var outOfScopeSiteId = Guid.NewGuid();

        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var admins = Substitute.For<IUserRepository>();
        var memberships = Substitute.For<ITenantMembershipRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        var verifier = Substitute.For<IOperationalScopeTargetOwnershipVerifier>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();

        currentUser.Id.Returns(callerId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        ids.TryDecrypt("self").Returns(callerId);
        ids.TryDecrypt("peer").Returns(peerId);
        ids.TryDecrypt("foreign-site").Returns(foreignSiteId);
        ids.TryDecrypt("restricted-site").Returns(outOfScopeSiteId);

        admins
            .GetByIdAsync(peerId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = peerId, TenantId = tenantId });
        verifier
            .VerifyAsync(tenantId, "Site", foreignSiteId, Arg.Any<CancellationToken>())
            .Returns(new OperationalScopeTargetOwnershipResult(false));
        verifier
            .VerifyAsync(tenantId, "Site", outOfScopeSiteId, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeTargetOwnershipResult(
                    true,
                    new OperationalScopeTarget(outOfScopeSiteId, Guid.Empty, Guid.Empty)
                )
            );
        scopeResolver
            .GetAccessibleSiteIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());

        var handler = new GrantOperationalScopeCommandHandler(
            grants,
            admins,
            memberships,
            uow,
            currentUser,
            ids,
            localizer,
            targetVerifiers: [verifier],
            scopeAccessResolver: scopeResolver
        );

        var selfRes = await handler.Handle(
            new GrantOperationalScopeCommand(
                "self",
                OperationalScopeTargetKind.Site,
                "restricted-site",
                "self",
                null
            ),
            CancellationToken.None
        );
        var foreignRes = await handler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Site,
                "foreign-site",
                "cross",
                null
            ),
            CancellationToken.None
        );
        var ceilingRes = await handler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Site,
                "restricted-site",
                "escalate",
                null
            ),
            CancellationToken.None
        );

        selfRes.IsFailure.Should().BeTrue();
        selfRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        foreignRes.IsFailure.Should().BeTrue();
        foreignRes.Error.Code.Should().Be(ErrorCodes.NotFound);
        ceilingRes.IsFailure.Should().BeTrue();
        ceilingRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await grants.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task GrantOperationalScope_RejectsNonProtectedSuperAdminWithoutDrillDown_AndBumpsStampOnGrantAndRevoke()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var unprotectedSuperId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var grantId = Guid.NewGuid();

        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var admins = Substitute.For<IUserRepository>();
        var memberships = Substitute.For<ITenantMembershipRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        var stamp = Substitute.For<IOperationalScopeCacheStampService>();
        var verifier = Substitute.For<IOperationalScopeTargetOwnershipVerifier>();

        currentUser.Id.Returns(callerId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        currentUser.IsSuperAdmin.Returns(true);

        ids.TryDecrypt("unprotected-super").Returns(unprotectedSuperId);
        ids.TryDecrypt("tenant").Returns(tenantId);
        ids.TryDecrypt("peer").Returns(peerId);
        ids.TryDecrypt("site").Returns(siteId);
        ids.TryDecrypt("grant").Returns(grantId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-grant");

        admins
            .GetByIdIgnoreFiltersAsync(unprotectedSuperId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = unprotectedSuperId,
                    IsActive = true,
                    IsSuperAdmin = true,
                    IsProtected = false,
                    TenantId = null,
                }
            );
        admins
            .GetWithRolesAsync(unprotectedSuperId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = unprotectedSuperId, AdminRoles = [] });
        admins
            .GetByIdAsync(peerId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = peerId, TenantId = tenantId });
        verifier
            .VerifyAsync(tenantId, "Site", siteId, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeTargetOwnershipResult(
                    true,
                    new OperationalScopeTarget(siteId, Guid.Empty, Guid.Empty)
                )
            );
        grants
            .GetByIdAsync(grantId, Arg.Any<CancellationToken>())
            .Returns(
                new OperationalScopeGrant
                {
                    Id = grantId,
                    AdminId = peerId,
                    TenantId = tenantId,
                    IsRevoked = false,
                }
            );

        var grantHandler = new GrantOperationalScopeCommandHandler(
            grants,
            admins,
            memberships,
            uow,
            currentUser,
            ids,
            localizer,
            targetVerifiers: [verifier],
            scopeCacheStamp: stamp
        );
        var revokeHandler = new RevokeOperationalScopeCommandHandler(
            grants,
            uow,
            currentUser,
            ids,
            localizer,
            stamp
        );

        var deniedCtx = await grantHandler.Handle(
            new GrantOperationalScopeCommand(
                "unprotected-super",
                OperationalScopeTargetKind.TenantContext,
                "tenant",
                "incident",
                DateTime.UtcNow.AddHours(1)
            ),
            CancellationToken.None
        );
        deniedCtx.IsFailure.Should().BeTrue();
        deniedCtx.Error.Code.Should().Be(ErrorCodes.NotFound);

        var granted = await grantHandler.Handle(
            new GrantOperationalScopeCommand(
                "peer",
                OperationalScopeTargetKind.Site,
                "site",
                "shift",
                null
            ),
            CancellationToken.None
        );
        granted.IsSuccess.Should().BeTrue();

        var revoked = await revokeHandler.Handle(
            new RevokeOperationalScopeCommand("grant"),
            CancellationToken.None
        );
        revoked.IsSuccess.Should().BeTrue();

        await stamp.Received(2).BumpAsync(peerId, tenantId, Arg.Any<CancellationToken>());
    }
}
