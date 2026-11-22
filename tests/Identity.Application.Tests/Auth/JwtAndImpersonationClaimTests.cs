using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Verifies signed admin-only <c>imp</c> claim issuance/validation and fail-closed session
/// lifecycle preservation across impersonation, refresh rotation, forced password change, and stop.
/// </summary>
public sealed class JwtAndImpersonationClaimTests
{
    private const string SigningSecret =
        "scripe-test-signing-key-at-least-64-chars-long-0123456789abcdef";

    private static JwtService CreateJwtService() =>
        new(
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions
                {
                    Secret = SigningSecret,
                    Issuer = "SCRIPE",
                    Audience = "SCRIPE",
                    ExpiryMinutes = 60,
                }
            )
        );

    private static ClaimsPrincipal ValidateJwt(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        return handler.ValidateToken(
            token,
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningSecret)),
                ValidateIssuer = true,
                ValidIssuer = "SCRIPE",
                ValidateAudience = true,
                ValidAudience = "SCRIPE",
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1),
            },
            out _
        );
    }

    private static CurrentUserService CreateCurrentUser(ClaimsPrincipal principal)
    {
        var context = new DefaultHttpContext { User = principal };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);

        return new CurrentUserService(
            accessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IAdminPermissionCache>()
        );
    }

    private static AdminResponse CreateAdminResponse(Admin admin) =>
        new(
            admin.Id.ToString(),
            admin.Username,
            admin.FirstName,
            admin.LastName,
            admin.PhoneNumber,
            admin.Email,
            admin.ProfileImageUrl,
            admin.IsActive,
            admin.LastLoginAt,
            admin.CreatedAt,
            admin.ModifiedAt,
            admin.Notes,
            Array.Empty<AdminRoleResponse>(),
            Array.Empty<string>(),
            admin.TenantId?.ToString(),
            null,
            admin.IsSuperAdmin,
            admin.IsProtected,
            admin.IsAccountActivated,
            admin.MustChangePassword
        );

    [Fact]
    public void GenerateAdminToken_WithImpersonatorId_EmitsSignedImpClaim_AndRejectsTamperedToken()
    {
        var jwtService = CreateJwtService();
        var targetAdminId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var token = jwtService.GenerateAdminToken(
            targetAdminId,
            "target.admin",
            tenantId,
            $"/{tenantId}/",
            mustChangePassword: false,
            impersonatorAdminId: impersonatorId
        );

        var principal = ValidateJwt(token);
        principal.FindFirst("imp")?.Value.Should().Be(impersonatorId.ToString("D"));
        principal.FindFirst("admin")?.Value.Should().Be("true");

        var currentUser = CreateCurrentUser(principal);
        currentUser.IsImpersonating.Should().BeTrue();
        currentUser.ImpersonatorAdminId.Should().Be(impersonatorId);

        // Tampering the payload signature must fail token validation cleanly.
        var parts = token.Split('.');
        var forged = $"{parts[0]}.{parts[1]}.invalid-signature";
        Action act = () => ValidateJwt(forged);
        act.Should().Throw<SecurityTokenException>();
    }

    [Fact]
    public void GenerateAdminToken_WithoutImpersonatorId_OmitsImpClaim_AndUserTokenNeverEmitsImp()
    {
        var jwtService = CreateJwtService();
        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var adminToken = jwtService.GenerateAdminToken(adminId, "normal.admin", null);
        var adminPrincipal = ValidateJwt(adminToken);
        adminPrincipal.FindFirst("imp").Should().BeNull();
        var currentAdmin = CreateCurrentUser(adminPrincipal);
        currentAdmin.IsImpersonating.Should().BeFalse();
        currentAdmin.ImpersonatorAdminId.Should().BeNull();

        var userToken = jwtService.GenerateUserToken(userId, "portal.user", Guid.NewGuid());
        var userPrincipal = ValidateJwt(userToken);
        userPrincipal.FindFirst("imp").Should().BeNull();
        userPrincipal.FindFirst("admin")?.Value.Should().Be("false");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void CurrentUserService_FailsClosed_WhenImpClaimIsMalformedOrEmpty(string rawImp)
    {
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim("admin", "true"),
                    new Claim("imp", rawImp),
                ],
                "Bearer"
            )
        );

        var currentUser = CreateCurrentUser(principal);

        currentUser.ImpersonatorAdminId.Should().BeNull();
        currentUser.IsImpersonating.Should().BeFalse();
    }

    [Fact]
    public async Task ImpersonateAdminCommandHandler_PassesCallerIdAsImpersonatorClaim()
    {
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        var target = new Admin
        {
            Id = targetId,
            Username = "target.admin",
            Email = "target@scripe.test",
            IsActive = true,
            TenantId = tenantId,
        };

        idEncryption.TryDecrypt("enc-target").Returns(targetId);
        adminRepo.GetWithRolesAsync(targetId, Arg.Any<CancellationToken>()).Returns(target);
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.Username.Returns("caller.admin");
        currentUser.IsAdmin.Returns(true);
        currentUser.Permissions.Returns(["admins.impersonate", "users.view"]);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        securityService
            .ExtractTokenData(target)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPPORT"],
                    Permissions: ["users.view"],
                    TenantId: tenantId,
                    HierarchyPath: $"/{tenantId}/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );
        jwtService
            .GenerateAdminToken(
                targetId,
                target.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                callerId
            )
            .Returns("impersonation-jwt");
        jwtService.GenerateRefreshToken().Returns("impersonation-refresh");

        var handler = new ImpersonateAdminCommandHandler(
            adminRepo,
            refreshRepo,
            jwtService,
            idEncryption,
            auditService,
            currentUser,
            securityService,
            permissionCache,
            unitOfWork,
            subscriptions,
            localizer
        );

        var result = await handler.Handle(
            new ImpersonateAdminCommand("enc-target"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("impersonation-jwt");
        jwtService
            .Received(1)
            .GenerateAdminToken(
                targetId,
                target.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                callerId
            );
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.AdminId == targetId && rt.ImpersonatorAdminId == callerId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task StopImpersonationCommandHandler_ClearsImpClaim_OnRestoredSession()
    {
        var impersonatedId = Guid.NewGuid();
        var originalId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = impersonatedId,
            ImpersonatorAdminId = originalId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };
        var originalAdmin = new Admin
        {
            Id = originalId,
            Username = "original.admin",
            Email = "orig@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
            TenantId = tenantId,
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(impersonatedId);
        currentUser.IsAdmin.Returns(true);
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(currentRefresh);
        adminRepo
            .GetWithRolesAsync(originalId, Arg.Any<CancellationToken>())
            .Returns(originalAdmin);
        securityService
            .ExtractTokenData(originalAdmin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPER_ADMIN"],
                    Permissions: ["admins.impersonate"],
                    TenantId: tenantId,
                    HierarchyPath: $"/{tenantId}/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );
        jwtService
            .GenerateAdminToken(
                originalId,
                originalAdmin.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                null
            )
            .Returns("restored-jwt");
        jwtService.GenerateRefreshToken().Returns("restored-refresh");
        refreshRepo
            .TryRevokeAsync(
                currentRefresh.Id,
                Arg.Any<string>(),
                "restored-refresh",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<bool>>>()(call.Arg<CancellationToken>())
            );

        var handler = new StopImpersonationCommandHandler(
            adminRepo,
            refreshRepo,
            jwtService,
            currentUser,
            securityService,
            permissionCache,
            unitOfWork,
            auditService,
            localizer
        );

        var result = await handler.Handle(
            new StopImpersonationCommand("imp-refresh-token"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("restored-jwt");
        jwtService
            .Received(1)
            .GenerateAdminToken(
                originalId,
                originalAdmin.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                null
            );
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.AdminId == originalId && rt.ImpersonatorAdminId == null
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefreshTokenCommandHandler_AdminRefresh_PreservesOrClearsImpClaimFromRefreshToken(
        bool isImpersonated
    )
    {
        var adminId = Guid.NewGuid();
        Guid? impersonatorId = isImpersonated ? Guid.NewGuid() : null;
        var admin = new Admin
        {
            Id = adminId,
            Username = "refreshed.admin",
            Email = "ref@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = false,
            TenantId = null,
        };
        var expiresAt = DateTime.UtcNow.AddHours(6);
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ImpersonatorAdminId = impersonatorId,
            Token = "old-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = expiresAt,
            StaySignedIn = true,
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        mapper
            .Map<AdminResponse>(Arg.Any<Admin>())
            .Returns(ci => CreateAdminResponse(ci.Arg<Admin>()));
        refreshRepo
            .GetByTokenAsync("old-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        if (impersonatorId.HasValue)
        {
            adminRepo
                .GetWithRolesAsync(impersonatorId.Value, Arg.Any<CancellationToken>())
                .Returns(
                    new Admin
                    {
                        Id = impersonatorId.Value,
                        Username = "impersonator.admin",
                        Email = "imp@scripe.test",
                        IsActive = true,
                        IsAccountActivated = true,
                        TenantId = null,
                    }
                );
        }
        securityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["MANAGER"],
                    Permissions: ["venues.view"],
                    TenantId: null,
                    HierarchyPath: "/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );
        jwtService
            .GenerateAdminToken(adminId, admin.Username, null, "/", false, impersonatorId)
            .Returns("rotated-admin-jwt");
        jwtService.GenerateRefreshToken().Returns("new-refresh-token");
        refreshRepo
            .TryRevokeAsync(
                refreshToken.Id,
                Arg.Any<string>(),
                "new-refresh-token",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<bool>>>()(call.Arg<CancellationToken>())
            );

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            adminRepo,
            userRepo,
            jwtService,
            unitOfWork,
            securityService,
            permissionCache,
            revocationCache,
            subscriptions,
            localizer,
            mapper
        );

        var result = await handler.Handle(
            new RefreshTokenCommand("old-refresh-token", "Browser", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("rotated-admin-jwt");
        jwtService
            .Received(1)
            .GenerateAdminToken(adminId, admin.Username, null, "/", false, impersonatorId);
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.ImpersonatorAdminId == impersonatorId
                    && (!isImpersonated || (rt.ExpiresAt == expiresAt && !rt.StaySignedIn))
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ForceChangePasswordCommandHandler_PreservesImpClaim_DuringImpersonatedRotation()
    {
        var adminId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "first.login.admin",
            Email = "first@scripe.test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
            TenantId = null,
        };
        var expiresAt = DateTime.UtcNow.AddHours(5);
        var existingRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ImpersonatorAdminId = impersonatorId,
            Token = "old-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = expiresAt,
            StaySignedIn = true,
        };

        var currentUser = Substitute.For<ICurrentUser>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var jwtService = Substitute.For<IJwtService>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();

        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => (string)ci[0]);
        localizer[Arg.Any<string>()].Returns(ci => (string)ci[0]);
        mapper
            .Map<AdminResponse>(Arg.Any<Admin>())
            .Returns(ci => CreateAdminResponse(ci.Arg<Admin>()));
        currentUser.Id.Returns(adminId);
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetWithRolesAsync(impersonatorId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = impersonatorId,
                    Username = "impersonator.admin",
                    Email = "imp@scripe.test",
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
        passwordHasher.Verify("StrongNew#2026", "old-hash").Returns(false);
        passwordHasher.Hash("StrongNew#2026").Returns("new-hash");
        passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        refreshRepo
            .GetByTokenAsync("old-refresh-token", Arg.Any<CancellationToken>())
            .Returns(existingRefresh);
        refreshRepo
            .TryRevokeAsync(
                existingRefresh.Id,
                Arg.Any<string>(),
                "rotated-refresh-token",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<bool>>>()(call.Arg<CancellationToken>())
            );
        securityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["MANAGER"],
                    Permissions: [],
                    TenantId: null,
                    HierarchyPath: "/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );
        jwtService
            .GenerateAdminToken(adminId, admin.Username, null, "/", false, impersonatorId)
            .Returns("fcp-impersonated-jwt");
        jwtService.GenerateRefreshToken().Returns("rotated-refresh-token");

        var handler = new ForceChangePasswordCommandHandler(
            currentUser,
            adminRepo,
            refreshRepo,
            passwordHasher,
            passwordValidator,
            securityService,
            permissionCache,
            jwtService,
            subscriptions,
            unitOfWork,
            auditService,
            mapper,
            localizer,
            Substitute.For<ILogger<ForceChangePasswordCommandHandler>>()
        );

        var result = await handler.Handle(
            new ForceChangePasswordCommand("StrongNew#2026", "StrongNew#2026", "old-refresh-token"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("fcp-impersonated-jwt");
        jwtService
            .Received(1)
            .GenerateAdminToken(adminId, admin.Username, null, "/", false, impersonatorId);
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.ImpersonatorAdminId == impersonatorId
                    && rt.ExpiresAt == expiresAt
                    && !rt.StaySignedIn
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ImpersonateAdminCommandHandler_RejectsNestedImpersonation_WhenCallerIsAlreadyImpersonating()
    {
        var callerId = Guid.NewGuid();
        var outerImpersonatorId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(callerId);
        currentUser.ImpersonatorAdminId.Returns(outerImpersonatorId);
        currentUser.IsImpersonating.Returns(true);
        idEncryption.TryDecrypt("enc-target").Returns(targetId);

        var handler = new ImpersonateAdminCommandHandler(
            adminRepo,
            refreshRepo,
            jwtService,
            idEncryption,
            auditService,
            currentUser,
            securityService,
            permissionCache,
            unitOfWork,
            subscriptions,
            localizer
        );

        var result = await handler.Handle(
            new ImpersonateAdminCommand("enc-target"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await adminRepo.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ImpersonateAdminCommandHandler_RejectsSelfImpersonation()
    {
        var selfId = Guid.NewGuid();
        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(selfId);
        currentUser.IsImpersonating.Returns(false);
        idEncryption.TryDecrypt("enc-self").Returns(selfId);

        var handler = new ImpersonateAdminCommandHandler(
            adminRepo,
            refreshRepo,
            jwtService,
            idEncryption,
            auditService,
            currentUser,
            securityService,
            permissionCache,
            unitOfWork,
            subscriptions,
            localizer
        );

        var result = await handler.Handle(
            new ImpersonateAdminCommand("enc-self"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.AdminCannotImpersonate);
        await adminRepo.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task RefreshTokenCommandHandler_RejectsImpersonatedRefresh_WhenImpersonatorSessionRevoked()
    {
        var adminId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ImpersonatorAdminId = impersonatorId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        revocationCache
            .IsTokenRevokedAsync(adminId, refreshToken.CreatedAt, Arg.Any<CancellationToken>())
            .Returns(false);
        revocationCache
            .IsTokenRevokedAsync(
                impersonatorId,
                refreshToken.CreatedAt,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            adminRepo,
            userRepo,
            jwtService,
            unitOfWork,
            securityService,
            permissionCache,
            revocationCache,
            subscriptions,
            localizer,
            mapper
        );

        var result = await handler.Handle(
            new RefreshTokenCommand("imp-refresh-token", "Browser", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("unactivated")]
    [InlineData("locked")]
    public async Task RefreshTokenCommandHandler_RejectsImpersonatedRefresh_WhenImpersonatorUnhealthy(
        string failureKind
    )
    {
        var adminId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var targetAdmin = new Admin
        {
            Id = adminId,
            Username = "target.admin",
            Email = "target@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
        };
        var impersonator = failureKind switch
        {
            "missing" => null,
            _ => new Admin
            {
                Id = impersonatorId,
                Username = "imp.admin",
                Email = "imp@scripe.test",
                IsActive = failureKind != "inactive",
                IsDeleted = failureKind == "deleted",
                IsAccountActivated = failureKind != "unactivated",
                LockoutEnd = failureKind == "locked" ? DateTime.UtcNow.AddHours(1) : null,
            },
        };
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ImpersonatorAdminId = impersonatorId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(targetAdmin);
        adminRepo
            .GetWithRolesAsync(impersonatorId, Arg.Any<CancellationToken>())
            .Returns(impersonator);

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            adminRepo,
            userRepo,
            jwtService,
            unitOfWork,
            securityService,
            permissionCache,
            revocationCache,
            subscriptions,
            localizer,
            mapper
        );

        var result = await handler.Handle(
            new RefreshTokenCommand("imp-refresh-token", "Browser", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        var expectedCode = failureKind switch
        {
            "missing" => ErrorCodes.SessionRevoked,
            "locked" => ErrorCodes.AccountLocked,
            _ => ErrorCodes.AccountDeactivated,
        };
        result.Error.Code.Should().Be(expectedCode);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("unactivated")]
    [InlineData("locked")]
    public async Task StopImpersonationCommandHandler_RejectsRestoration_WhenOriginalAdminUnhealthy(
        string failureKind
    )
    {
        var impersonatedId = Guid.NewGuid();
        var originalId = Guid.NewGuid();
        var currentRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = impersonatedId,
            ImpersonatorAdminId = originalId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };
        var originalAdmin = new Admin
        {
            Id = originalId,
            Username = "original.admin",
            Email = "orig@scripe.test",
            IsActive = failureKind != "inactive",
            IsDeleted = failureKind == "deleted",
            IsAccountActivated = failureKind != "unactivated",
            LockoutEnd = failureKind == "locked" ? DateTime.UtcNow.AddHours(1) : null,
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var localizer = Substitute.For<ILocalizer>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        currentUser.Id.Returns(impersonatedId);
        currentUser.IsAdmin.Returns(true);
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(currentRefresh);
        adminRepo
            .GetWithRolesAsync(originalId, Arg.Any<CancellationToken>())
            .Returns(originalAdmin);

        var handler = new StopImpersonationCommandHandler(
            adminRepo,
            refreshRepo,
            jwtService,
            currentUser,
            securityService,
            permissionCache,
            unitOfWork,
            auditService,
            localizer
        );

        var result = await handler.Handle(
            new StopImpersonationCommand("imp-refresh-token"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result
            .Error.Code.Should()
            .Be(failureKind == "locked" ? ErrorCodes.AccountLocked : ErrorCodes.AccountDeactivated);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("inactive")]
    [InlineData("locked")]
    public async Task ForceChangePasswordCommandHandler_RejectsImpersonatedRotation_WhenImpersonatorRevokedOrUnhealthy(
        string failureKind
    )
    {
        var adminId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            Username = "first.login.admin",
            Email = "first@scripe.test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
        };
        var existingRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ImpersonatorAdminId = impersonatorId,
            Token = "old-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(6),
        };
        var impersonator = new Admin
        {
            Id = impersonatorId,
            Username = "imp.admin",
            Email = "imp@scripe.test",
            IsActive = failureKind != "inactive",
            IsAccountActivated = true,
            LockoutEnd = failureKind == "locked" ? DateTime.UtcNow.AddHours(1) : null,
        };

        var currentUser = Substitute.For<ICurrentUser>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var jwtService = Substitute.For<IJwtService>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();

        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => (string)ci[0]);
        localizer[Arg.Any<string>()].Returns(ci => (string)ci[0]);
        currentUser.Id.Returns(adminId);
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetWithRolesAsync(impersonatorId, Arg.Any<CancellationToken>())
            .Returns(impersonator);
        passwordHasher.Verify("StrongNew#2026", "old-hash").Returns(false);
        passwordHasher.Hash("StrongNew#2026").Returns("new-hash");
        passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        refreshRepo
            .GetByTokenAsync("old-refresh-token", Arg.Any<CancellationToken>())
            .Returns(existingRefresh);
        revocationCache
            .IsTokenRevokedAsync(
                impersonatorId,
                existingRefresh.CreatedAt,
                Arg.Any<CancellationToken>()
            )
            .Returns(failureKind == "revoked");

        var handler = new ForceChangePasswordCommandHandler(
            currentUser,
            adminRepo,
            refreshRepo,
            passwordHasher,
            passwordValidator,
            securityService,
            permissionCache,
            jwtService,
            subscriptions,
            unitOfWork,
            auditService,
            mapper,
            localizer,
            Substitute.For<ILogger<ForceChangePasswordCommandHandler>>(),
            accountRevocationCache: revocationCache
        );

        var result = await handler.Handle(
            new ForceChangePasswordCommand("StrongNew#2026", "StrongNew#2026", "old-refresh-token"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        var expectedCode = failureKind switch
        {
            "revoked" => ErrorCodes.SessionRevoked,
            "locked" => ErrorCodes.AccountLocked,
            _ => ErrorCodes.AccountDeactivated,
        };
        result.Error.Code.Should().Be(expectedCode);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
