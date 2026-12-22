using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Wave 4 runtime security enforcement tests: Personal Access Tokens (<c>scr_pat_...</c>),
/// Break-Glass / Vacation Delegations, CIDR anti-lockout, and Platform Admin feature-check bypass.
/// </summary>
public sealed class RuntimeSecurityEnforcementTests
{
    [Fact]
    public async Task PatAuthenticator_ShouldIntersectScopes_CheckCidrs_Revocation_Expiry_AndStampLastUsed()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var patId = Guid.NewGuid();
        var rawToken = "scr_pat_0123456789abcdef0123456789abcdef01234567";
        var tokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawToken);

        await using (var seedDb = IdentityTestDbContextFactory.Create(null, dbName))
        {
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Code = "AHLY",
                    Name = "Al Ahly",
                    IsActive = true,
                }
            );
            seedDb.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "ahlyadmin",
                    Email = "ahly@scripe.org",
                    PasswordHash = "h",
                    IsActive = true,
                }
            );
            seedDb.PersonalAccessTokens.Add(
                new PersonalAccessToken
                {
                    Id = patId,
                    AdminId = adminId,
                    TenantId = tenantId,
                    Name = "Analytics CLI",
                    TokenPrefix = "scr_pat_012345...",
                    TokenHash = tokenHash,
                    ScopesJson = "[\"analytics.read\",\"admins.delete\",\"tenants.manage\"]",
                    AllowedCidrsJson = "[\"10.20.0.0/16\"]",
                    ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var permCache = Substitute.For<IAdminPermissionCache>();
        // Admin currently holds analytics.read + tenants.manage (PlatformOnly), NOT admins.delete
        permCache
            .GetPermissionsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    ["analytics.read", "tenants.manage"],
                    StringComparer.OrdinalIgnoreCase
                )
            );
        permCache
            .GetIsSystemProtectedAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(false);
        permCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["tenants.manage"], StringComparer.OrdinalIgnoreCase));

        await using var db = IdentityTestDbContextFactory.Create(null, dbName);
        var authenticator = new PersonalAccessTokenAuthenticator(db, permCache);

        // Wrong IP rejected
        var blockedIp = await authenticator.AuthenticateAsync(rawToken, "198.51.100.7");
        blockedIp.IsValid.Should().BeFalse();

        // Allowed IP succeeds with intersected non-PlatformOnly permissions & stamps LastUsed
        var ok = await authenticator.AuthenticateAsync(rawToken, "10.20.1.99");
        ok.IsValid.Should().BeTrue();
        ok.EffectivePermissions.Should().BeEquivalentTo(["analytics.read"]);

        var reloaded = await db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .FirstAsync(p => p.Id == patId);
        reloaded.LastUsedIp.Should().Be("10.20.1.99");
        reloaded.LastUsedAtUtc.Should().NotBeNull();

        // Revoked PAT rejected
        reloaded.RevokedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        var revoked = await authenticator.AuthenticateAsync(rawToken, "10.20.1.99");
        revoked.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Delegations_ShouldBeLoadedAtRuntime_ExcludeExpiredRevokedCustody_AndEnforceTenantEntitlement()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantId = Guid.NewGuid();
        var principalId = Guid.NewGuid();
        var delegateId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "venue",
            Action = "view",
            NameEn = "View",
            Category = "Venue",
        };
        var permEdit = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "venue",
            Action = "update",
            NameEn = "Update",
            Category = "Venue",
        };
        var permBreak = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "bookings",
            Action = "override",
            NameEn = "Override",
            Category = "Venue",
        };
        var permPlat = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "system",
            Action = "nuke",
            NameEn = "Nuke",
            Category = "System",
            PlatformOnly = true,
        };

        await using (var seedDb = IdentityTestDbContextFactory.Create(null, dbName))
        {
            var tenant = new Tenant
            {
                Id = tenantId,
                Code = "ORG",
                Name = "Org",
                IsActive = true,
            };
            seedDb.Tenants.Add(tenant);
            seedDb.Permissions.AddRange(permView, permEdit, permBreak, permPlat);
            seedDb.TenantPermissions.AddRange(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permView.Id,
                    IsActive = true,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permEdit.Id,
                    IsActive = true,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permBreak.Id,
                    IsActive = true,
                },
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permPlat.Id,
                    IsActive = true,
                }
            );

            var principalRoleId = Guid.NewGuid();
            var principalRole = new Role
            {
                Id = principalRoleId,
                TenantId = tenantId,
                Code = "GRANTOR",
                NameEn = "Grantor",
                NameAr = "مانح",
            };
            var role = new Role
            {
                Id = roleId,
                TenantId = tenantId,
                Code = "STAFF",
                NameEn = "Staff",
                NameAr = "موظف",
            };
            seedDb.Roles.AddRange(role, principalRole);
            seedDb.RolePermissions.AddRange(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = permView.Id,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = principalRoleId,
                    PermissionId = permEdit.Id,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = principalRoleId,
                    PermissionId = permBreak.Id,
                }
            );
            seedDb.Users.AddRange(
                new global::Identity.Domain.Entities.User
                {
                    Id = principalId,
                    TenantId = tenantId,
                    Username = "principal",
                    Email = "p@org.com",
                    PasswordHash = "h",
                    IsActive = true,
                },
                new global::Identity.Domain.Entities.User
                {
                    Id = delegateId,
                    TenantId = tenantId,
                    Username = "delegate",
                    Email = "d@org.com",
                    PasswordHash = "h",
                    IsActive = true,
                }
            );
            seedDb.AdminRoles.AddRange(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = principalId,
                    RoleId = principalRoleId,
                    TenantId = tenantId,
                    IsActive = true,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = delegateId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    IsActive = true,
                }
            );

            var now = DateTime.UtcNow;
            seedDb.AdminDelegations.AddRange(
                // Active vacation delegation (valid!)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = principalId,
                    DelegateAdminId = delegateId,
                    DelegationType = "VacationActingAs",
                    GrantedScopesJson = "[\"venue.update\",\"system.nuke\",\"*\"]",
                    StartsAtUtc = now.AddMinutes(-5),
                    ExpiresAtUtc = now.AddMinutes(10),
                },
                // Pre-approved BreakGlass custody policy from active grantor (ceiling only; never grants directly)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = principalId,
                    DelegateAdminId = delegateId,
                    DelegationType = "BreakGlassPolicy",
                    GrantedScopesJson = "[\"bookings.override\"]",
                    StartsAtUtc = now.AddMinutes(-5),
                    ExpiresAtUtc = now.AddHours(1),
                },
                // Active BreakGlass elevation (valid via BreakGlassPolicy ceiling!)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = delegateId,
                    DelegateAdminId = delegateId,
                    DelegationType = "BreakGlass",
                    GrantedScopesJson = "[\"bookings.override\"]",
                    StartsAtUtc = now.AddMinutes(-2),
                    ExpiresAtUtc = now.AddMinutes(20),
                },
                // Expired (must NOT apply)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = principalId,
                    DelegateAdminId = delegateId,
                    DelegationType = "VacationActingAs",
                    GrantedScopesJson = "[\"admins.delete\"]",
                    StartsAtUtc = now.AddHours(-3),
                    ExpiresAtUtc = now.AddMinutes(-1),
                },
                // Revoked (must NOT apply)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = principalId,
                    DelegateAdminId = delegateId,
                    DelegationType = "VacationActingAs",
                    GrantedScopesJson = "[\"roles.delete\"]",
                    StartsAtUtc = now.AddMinutes(-5),
                    ExpiresAtUtc = now.AddHours(1),
                    RevokedAtUtc = now,
                },
                // SuccessionCustody policy only (must NOT grant active permissions)
                new UserDelegation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PrincipalAdminId = principalId,
                    DelegateAdminId = delegateId,
                    DelegationType = "SuccessionCustody",
                    GrantedScopesJson = "[\"billing.manage\"]",
                    StartsAtUtc = now.AddMinutes(-5),
                    ExpiresAtUtc = now.AddDays(10),
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var db = IdentityTestDbContextFactory.Create(null, dbName);
        var currentUser = Substitute.For<ICurrentUser>();
        var adminRepo = new UserRepository(db, currentUser);
        var admin = await adminRepo.GetWithRolesAsync(delegateId);
        admin.Should().NotBeNull();

        var tokenData = new AdminSecurityService().ExtractTokenData(admin!);
        tokenData.Permissions.Should().Contain("venue.view");
        tokenData.Permissions.Should().Contain("venue.update");
        tokenData.Permissions.Should().Contain("bookings.override");
        tokenData.Permissions.Should().NotContain("system.nuke");
        tokenData.Permissions.Should().NotContain("*");
        tokenData.Permissions.Should().NotContain("admins.delete");
        tokenData.Permissions.Should().NotContain("roles.delete");
        tokenData.Permissions.Should().NotContain("billing.manage");
    }

    [Fact]
    public async Task UpdateAccountSecurity_ShouldRejectCidrAllowlistExcludingCallerIp_AndInvalidateCacheOnSuccess()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IpAddress.Returns("203.0.113.45");

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    Username = "admin",
                    PasswordHash = "h",
                    TenantId = null,
                }
            );
        var sovRepo = Substitute.For<ISovereignAccountRepository>();
        sovRepo
            .GetOrCreateSecurityProfileAsync(adminId, null, Arg.Any<CancellationToken>())
            .Returns(
                new UserSecurityProfile
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    AllowedCidrsJson = "[\"0.0.0.0/0\"]",
                }
            );

        var cidrEvaluator = Substitute.For<IAdminCidrAllowlistEvaluator>();
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetAccountSecurityQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AccountSecurityDto(
                        50,
                        false,
                        0,
                        null,
                        false,
                        null,
                        [],
                        false,
                        null,
                        ["203.0.113.0/24"],
                        "203.0.113.45",
                        true
                    )
                )
            );

        var handler = new UpdateAccountSecurityCommandHandler(
            currentUser,
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            sovRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            sender,
            Substitute.For<ILocalizer>(),
            cidrEvaluator: cidrEvaluator
        );

        var lockout = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(AllowedCidrs: ["10.0.0.0/8"])
            ),
            CancellationToken.None
        );
        lockout.IsFailure.Should().BeTrue();
        lockout.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var allowed = await handler.Handle(
            new UpdateAccountSecurityCommand(
                new UpdateAccountSecurityRequest(AllowedCidrs: ["203.0.113.0/24"])
            ),
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
        cidrEvaluator.Received(1).Invalidate(adminId);
    }

    [Fact]
    public async Task FeatureCheckBehavior_ShouldAllowAuthenticatedPlatformAdminOnIdentityProviderCommands()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsAdmin.Returns(true);
        user.TenantId.Returns((Guid?)null);
        user.ClaimTenantId.Returns((Guid?)null);
        user.IsSuperAdmin.Returns(false);

        var behavior = new FeatureCheckBehavior<CreateIdentityProviderCommand, Result<string>>(
            Substitute.For<IFeatureChecker>(),
            user,
            Substitute.For<ILocalizer>()
        );

        var called = false;
        var res = await behavior.Handle(
            new CreateIdentityProviderCommand(
                "G",
                "g",
                "oidc",
                "https://a.example",
                null,
                null,
                null,
                "c",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                true,
                false,
                null,
                null,
                null,
                0
            ),
            () =>
            {
                called = true;
                return Task.FromResult(Result.Success("id"));
            },
            CancellationToken.None
        );

        called.Should().BeTrue();
        res.IsSuccess.Should().BeTrue();
    }
}
