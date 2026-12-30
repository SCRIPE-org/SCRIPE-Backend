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
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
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
/// Verifies signed user-only <c>imp</c> claim issuance/validation and fail-closed session
/// lifecycle preservation across impersonation, refresh rotation, forced password change, and stop.
/// </summary>
public sealed class JwtAndImpersonationClaimTests
{
    private const string SigningSecret =
        "scripe-test-signing-key-at-least-64-chars-long-0123456789abcdef";

    private static JwtService CreateJwtService(IHttpContextAccessor? accessor = null) =>
        new(
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions
                {
                    Secret = SigningSecret,
                    Issuer = "SCRIPE",
                    Audience = "SCRIPE",
                    ExpiryMinutes = 60,
                }
            ),
            accessor
        );

    [Fact]
    public void RelayDelivery_BindsOnlyTheIssuedTokenInTheAuthenticatedRequest()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        var context = new DefaultHttpContext();
        accessor.HttpContext.Returns(context);
        var service = CreateJwtService(accessor);
        var delivery = new SessionRelayDelivery();
        context.Features.Set(delivery);
        var customer = service.GenerateCustomerAccountToken(
            Guid.NewGuid(),
            "portal.user",
            Guid.NewGuid()
        );
        delivery.Match(customer).Should().Be("customer_account");
        delivery.Match(customer + "x").Should().BeNull();
        service.GetRelayResponsePrincipalType(customer + "x").Should().BeNull();
        var user = service.GenerateUserToken(Guid.NewGuid(), "user", null);
        delivery.Match(customer).Should().BeNull();
        delivery.Match(user).Should().Be("user");
        var other = new DefaultHttpContext();
        accessor.HttpContext.Returns(other);
        var later = new SessionRelayDelivery();
        other.Features.Set(later);
        later.Match(user).Should().BeNull();
        var stale = service.GenerateUserToken(
            Guid.NewGuid(),
            "expired",
            null,
            issuedAtUtc: DateTimeOffset.UtcNow.AddDays(-1)
        );
        later.Match(stale).Should().BeNull();
        service.GetRelayResponsePrincipalType(stale).Should().BeNull();
        service.ValidateToken(stale).isValid.Should().BeFalse();
    }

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
            Substitute.For<IUserPermissionCache>()
        );
    }

    private static UserResponse CreateUserResponse(global::Identity.Domain.Entities.User user) =>
        new(
            user.Id.ToString(),
            user.Username,
            user.FirstName,
            user.LastName,
            user.PhoneNumber,
            user.Email,
            user.ProfileImageUrl,
            user.IsActive,
            user.LastLoginAt,
            user.CreatedAt,
            user.ModifiedAt,
            user.Notes,
            Array.Empty<UserRoleResponse>(),
            Array.Empty<string>(),
            user.TenantId?.ToString(),
            null,
            user.IsSuperUser,
            user.IsProtected,
            user.IsAccountActivated,
            user.MustChangePassword
        );

    [Fact]
    public void GenerateUserToken_WithImpersonatorId_EmitsSignedImpClaim_AndRejectsTamperedToken()
    {
        var jwtService = CreateJwtService();
        var targetUserId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var token = jwtService.GenerateUserToken(
            targetUserId,
            "target.user",
            tenantId,
            $"/{tenantId}/",
            mustChangePassword: false,
            impersonatorUserId: impersonatorId
        );

        var principal = ValidateJwt(token);
        principal.FindFirst("imp")?.Value.Should().Be(impersonatorId.ToString("D"));
        principal.FindFirst("operational_user")?.Value.Should().Be("true");

        var currentUser = CreateCurrentUser(principal);
        currentUser.IsImpersonating.Should().BeTrue();
        currentUser.ImpersonatorUserId.Should().Be(impersonatorId);

        // Tampering the payload signature must fail token validation cleanly.
        var parts = token.Split('.');
        var forged = $"{parts[0]}.{parts[1]}.invalid-signature";
        Action act = () => ValidateJwt(forged);
        act.Should().Throw<SecurityTokenException>();
    }

    [Fact]
    public void GenerateUserToken_WithoutImpersonatorId_OmitsImpClaim_AndUserTokenNeverEmitsImp()
    {
        var jwtService = CreateJwtService();
        var userId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();

        var userToken = jwtService.GenerateUserToken(userId, "normal.user", null);
        var userPrincipal = ValidateJwt(userToken);
        userPrincipal.FindFirst("imp").Should().BeNull();
        var currentUser = CreateCurrentUser(userPrincipal);
        currentUser.IsImpersonating.Should().BeFalse();
        currentUser.ImpersonatorUserId.Should().BeNull();

        var customerAccountToken = jwtService.GenerateCustomerAccountToken(
            customerAccountId,
            "portal.user",
            Guid.NewGuid()
        );
        jwtService.GetRelayResponsePrincipalType(userToken).Should().Be("user");
        jwtService.GetRelayResponsePrincipalType(customerAccountToken).Should().Be("customer_account");
        jwtService.GetRelayResponsePrincipalType("invalid").Should().BeNull();
        var customerAccountPrincipal = ValidateJwt(customerAccountToken);
        customerAccountPrincipal.FindFirst("imp").Should().BeNull();
        customerAccountPrincipal.FindFirst("operational_user")?.Value.Should().Be("false");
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
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim("imp", rawImp),
                ],
                "Bearer"
            )
        );

        var currentUser = CreateCurrentUser(principal);

        currentUser.ImpersonatorUserId.Should().BeNull();
        currentUser.IsImpersonating.Should().BeFalse();
    }

    [Fact]
    public async Task ImpersonateUserCommandHandler_PassesCallerIdAsImpersonatorClaim()
    {
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        var target = new global::Identity.Domain.Entities.User
        {
            Id = targetId,
            Username = "target.user",
            Email = "target@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
            TenantId = tenantId,
        };

        idEncryption.TryDecrypt("enc-target").Returns(targetId);
        userRepo.GetWithRolesAsync(targetId, Arg.Any<CancellationToken>()).Returns(target);
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.TenantHierarchyPath.Returns($"/{tenantId}/");
        currentUser.Username.Returns("caller.user");
        currentUser.IsOperationalUser.Returns(true);
        currentUser.Permissions.Returns(["users.impersonate", "customer-accounts.view"]);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        securityService
            .ExtractTokenData(target)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPPORT"],
                    Permissions: ["customer-accounts.view"],
                    TenantId: tenantId,
                    HierarchyPath: $"/{tenantId}/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );
        jwtService
            .GenerateUserToken(
                targetId,
                target.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                callerId
            )
            .Returns("impersonation-jwt");
        jwtService.GenerateRefreshToken().Returns("impersonation-refresh");

        var handler = new ImpersonateUserCommandHandler(
            userRepo,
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
            new ImpersonateUserCommand("enc-target"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("impersonation-jwt");
        jwtService
            .Received(1)
            .GenerateUserToken(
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
                    rt.UserId == targetId && rt.ImpersonatorUserId == callerId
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
            UserId = impersonatedId,
            ImpersonatorUserId = originalId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };
        var originalUser = new global::Identity.Domain.Entities.User
        {
            Id = originalId,
            Username = "original.user",
            Email = "orig@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
            TenantId = tenantId,
        };

        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(impersonatedId);
        currentUser.IsOperationalUser.Returns(true);
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(currentRefresh);
        userRepo
            .GetWithRolesAsync(originalId, Arg.Any<CancellationToken>())
            .Returns(originalUser);
        securityService
            .ExtractTokenData(originalUser)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPER_USER"],
                    Permissions: ["users.impersonate"],
                    TenantId: tenantId,
                    HierarchyPath: $"/{tenantId}/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );
        jwtService
            .GenerateUserToken(
                originalId,
                originalUser.Username,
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
            userRepo,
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
            .GenerateUserToken(
                originalId,
                originalUser.Username,
                tenantId,
                $"/{tenantId}/",
                false,
                null
            );
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.UserId == originalId && rt.ImpersonatorUserId == null
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefreshTokenCommandHandler_UserRefresh_PreservesOrClearsImpClaimFromRefreshToken(
        bool isImpersonated
    )
    {
        var userId = Guid.NewGuid();
        Guid? impersonatorId = isImpersonated ? Guid.NewGuid() : null;
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "refreshed.user",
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
            UserId = userId,
            ImpersonatorUserId = impersonatorId,
            Token = "old-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = expiresAt,
            StaySignedIn = true,
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(ci => CreateUserResponse(ci.Arg<global::Identity.Domain.Entities.User>()));
        refreshRepo
            .GetByTokenAsync("old-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        if (impersonatorId.HasValue)
        {
            userRepo
                .GetWithRolesAsync(impersonatorId.Value, Arg.Any<CancellationToken>())
                .Returns(
                    new global::Identity.Domain.Entities.User
                    {
                        Id = impersonatorId.Value,
                        Username = "impersonator.user",
                        Email = "imp@scripe.test",
                        IsActive = true,
                        IsAccountActivated = true,
                        TenantId = null,
                    }
                );
        }
        securityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["MANAGER"],
                    Permissions: ["venues.view"],
                    TenantId: null,
                    HierarchyPath: "/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );
        jwtService
            .GenerateUserToken(userId, user.Username, null, "/", false, impersonatorId)
            .Returns("rotated-user-jwt");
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
            userRepo,
            customerAccountRepo,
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
            new RefreshTokenCommand(
                "old-refresh-token",
                "Browser",
                "127.0.0.1",
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("rotated-user-jwt");
        jwtService
            .Received(1)
            .GenerateUserToken(userId, user.Username, null, "/", false, impersonatorId);
        await refreshRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.ImpersonatorUserId == impersonatorId
                    && (!isImpersonated || (rt.ExpiresAt == expiresAt && !rt.StaySignedIn))
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ForceChangePasswordCommandHandler_RefusesImpersonatedCallerAtEntry()
    {
        var userId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var jwtService = Substitute.For<IJwtService>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();

        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => (string)ci[0]);
        localizer[Arg.Any<string>()].Returns(ci => (string)ci[0]);
        currentUser.Id.Returns(userId);
        currentUser.IsImpersonating.Returns(true);
        currentUser.ImpersonatorUserId.Returns(impersonatorId);

        var handler = new ForceChangePasswordCommandHandler(
            currentUser,
            userRepo,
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

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await userRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ImpersonateUserCommandHandler_RejectsNestedImpersonation_WhenCallerIsAlreadyImpersonating()
    {
        var callerId = Guid.NewGuid();
        var outerImpersonatorId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(callerId);
        currentUser.ImpersonatorUserId.Returns(outerImpersonatorId);
        currentUser.IsImpersonating.Returns(true);
        idEncryption.TryDecrypt("enc-target").Returns(targetId);

        var handler = new ImpersonateUserCommandHandler(
            userRepo,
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
            new ImpersonateUserCommand("enc-target"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await userRepo.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ImpersonateUserCommandHandler_RejectsSelfImpersonation()
    {
        var selfId = Guid.NewGuid();
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var auditService = Substitute.For<IAuditService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns(selfId);
        currentUser.IsImpersonating.Returns(false);
        idEncryption.TryDecrypt("enc-self").Returns(selfId);

        var handler = new ImpersonateUserCommandHandler(
            userRepo,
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
            new ImpersonateUserCommand("enc-self"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.UserCannotImpersonate);
        await userRepo.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task RefreshTokenCommandHandler_RejectsImpersonatedRefresh_WhenImpersonatorSessionRevoked()
    {
        var userId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ImpersonatorUserId = impersonatorId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        revocationCache
            .IsTokenRevokedAsync(userId, refreshToken.CreatedAt, Arg.Any<CancellationToken>())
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
            userRepo,
            customerAccountRepo,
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
            new RefreshTokenCommand(
                "imp-refresh-token",
                "Browser",
                "127.0.0.1",
                ExpectedPrincipalType: "user"
            ),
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
        var userId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var targetUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "target.user",
            Email = "target@scripe.test",
            IsActive = true,
            IsAccountActivated = true,
        };
        var impersonator = failureKind switch
        {
            "missing" => null,
            _ => new global::Identity.Domain.Entities.User
            {
                Id = impersonatorId,
                Username = "imp.user",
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
            UserId = userId,
            ImpersonatorUserId = impersonatorId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var localizer = Substitute.For<ILocalizer>();
        var mapper = Substitute.For<IMapper>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(refreshToken);
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(targetUser);
        userRepo
            .GetWithRolesAsync(impersonatorId, Arg.Any<CancellationToken>())
            .Returns(impersonator);

        var handler = new RefreshTokenCommandHandler(
            refreshRepo,
            userRepo,
            customerAccountRepo,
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
            new RefreshTokenCommand(
                "imp-refresh-token",
                "Browser",
                "127.0.0.1",
                ExpectedPrincipalType: "user"
            ),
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
    public async Task StopImpersonationCommandHandler_RejectsRestoration_WhenOriginalUserUnhealthy(
        string failureKind
    )
    {
        var impersonatedId = Guid.NewGuid();
        var originalId = Guid.NewGuid();
        var currentRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = impersonatedId,
            ImpersonatorUserId = originalId,
            Token = "imp-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(7),
        };
        var originalUser = new global::Identity.Domain.Entities.User
        {
            Id = originalId,
            Username = "original.user",
            Email = "orig@scripe.test",
            IsActive = failureKind != "inactive",
            IsDeleted = failureKind == "deleted",
            IsAccountActivated = failureKind != "unactivated",
            LockoutEnd = failureKind == "locked" ? DateTime.UtcNow.AddHours(1) : null,
        };

        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var jwtService = Substitute.For<IJwtService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var localizer = Substitute.For<ILocalizer>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        currentUser.Id.Returns(impersonatedId);
        currentUser.IsOperationalUser.Returns(true);
        refreshRepo
            .GetByTokenAsync("imp-refresh-token", Arg.Any<CancellationToken>())
            .Returns(currentRefresh);
        userRepo
            .GetWithRolesAsync(originalId, Arg.Any<CancellationToken>())
            .Returns(originalUser);

        var handler = new StopImpersonationCommandHandler(
            userRepo,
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
    public async Task ForceChangePasswordCommandHandler_RejectsImpersonatedRefreshToken_RegardlessOfImpersonatorState(
        string failureKind
    )
    {
        var userId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "first.login.user",
            Email = "first@scripe.test",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = true,
        };
        var existingRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ImpersonatorUserId = impersonatorId,
            Token = "old-refresh-token",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = DateTime.UtcNow.AddHours(6),
        };
        var impersonator = new global::Identity.Domain.Entities.User
        {
            Id = impersonatorId,
            Username = "imp.user",
            Email = "imp@scripe.test",
            IsActive = failureKind != "inactive",
            IsAccountActivated = true,
            LockoutEnd = failureKind == "locked" ? DateTime.UtcNow.AddHours(1) : null,
        };

        var currentUser = Substitute.For<ICurrentUser>();
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        var securityService = Substitute.For<IUserSecurityService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var jwtService = Substitute.For<IJwtService>();
        var subscriptions = Substitute.For<ISubscriptionStatusProvider>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var auditService = Substitute.For<IAuditService>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();
        var revocationCache = Substitute.For<IAccountRevocationCache>();

        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => (string)ci[0]);
        localizer[Arg.Any<string>()].Returns(ci => (string)ci[0]);
        currentUser.Id.Returns(userId);
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        userRepo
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
            userRepo,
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
        result.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await refreshRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
