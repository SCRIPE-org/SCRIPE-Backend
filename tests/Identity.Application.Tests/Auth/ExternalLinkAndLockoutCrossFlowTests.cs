using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Cross-flow security interaction tests covering external account unlinking lockout protection,
/// external IdP sign-in into MFA-enabled accounts, and consistent locked/inactive principal
/// blocking across Sudo, Refresh, Passkey, and External Auth Handoff redemption flows.
/// </summary>
public sealed class ExternalLinkAndLockoutCrossFlowTests
{
    [Fact]
    public async Task UnlinkExternalAccount_ShouldBlockRemovingSoleLoginMethod_ForUserAndCustomerAccount()
    {
        var userId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "sso.only",
            PasswordHash = "",
        };

        var extRepo = Substitute.For<IExternalLoginRepository>();
        extRepo
            .GetByIdAsync(linkId, Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    Id = linkId,
                    UserId = userId,
                    ProviderName = "google",
                    ProviderKey = "g-1",
                }
            );
        extRepo.CountByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(1);

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.CountByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(0);

        var userUnlink = new UnlinkUserExternalAccountCommandHandler(
            extRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            userRepo,
            passkeyRepo
        );

        // No password, no passkey, single external link -> blocked!
        var blocked = await userUnlink.Handle(
            new UnlinkUserExternalAccountCommand(userId, linkId),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        // Once a passkey is enrolled, unlinking the sole external provider succeeds.
        passkeyRepo.CountByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(1);
        var allowedWithPasskey = await userUnlink.Handle(
            new UnlinkUserExternalAccountCommand(userId, linkId),
            CancellationToken.None
        );
        allowedWithPasskey.IsSuccess.Should().BeTrue();

        // User unlink: no password, no verified phone, single external link -> blocked!
        var customerAccountId = Guid.NewGuid();
        var userLinkId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "u.sso",
            PasswordHash = "",
            IsPhoneVerified = false,
        };
        extRepo
            .GetByIdAsync(userLinkId, Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    Id = userLinkId,
                    CustomerAccountId = customerAccountId,
                    ProviderName = "google",
                    ProviderKey = "u-1",
                }
            );
        extRepo
            .CountByCustomerAccountIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(1);
        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var customerAccountUnlink = new UnlinkCustomerAccountExternalAccountCommandHandler(
            extRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            customerAccountRepo
        );
        (
            await customerAccountUnlink.Handle(
                new UnlinkCustomerAccountExternalAccountCommand(customerAccountId, userLinkId),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        customerAccount.IsPhoneVerified = true;
        customerAccount.PhoneNumber = "+201000000001";
        (
            await customerAccountUnlink.Handle(
                new UnlinkCustomerAccountExternalAccountCommand(customerAccountId, userLinkId),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task ExternalLogin_IntoMfaAccount_ShouldForceMfaChallenge_WithZeroTokens()
    {
        var customerAccountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            TenantId = tenantId,
            Username = "mfa.user",
            Email = "mfa.user@club.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "USER-TOTP",
            Tenant = new Tenant { Id = tenantId, IsActive = true },
        };

        var extAuth = Substitute.For<IExternalAuthService>();
        extAuth
            .ValidateTokenAsync("google", "id-tok", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalUserInfo(
                    "g-sub-1",
                    AuthProvider.Google,
                    "mfa.user@club.test",
                    true,
                    "Mfa",
                    "User",
                    null
                )
            );

        var extRepo = Substitute.For<IExternalLoginRepository>();
        extRepo
            .GetByProviderAsync("google", "g-sub-1", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccountId,
                    ProviderName = "google",
                    ProviderKey = "g-sub-1",
                }
            );

        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var pendingTickets = Substitute.For<ITwoFactorPendingTicketService>();
        pendingTickets
            .IssueForCustomerAccountAsync(
                customerAccountId,
                "user:external:google",
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns("pending-mfa-ticket-1");

        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);

        var handler = new ExternalLoginCommandHandler(
            extAuth,
            extRepo,
            customerAccountRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            pendingTickets,
            Substitute.For<IIdentityUnitOfWork>(),
            l
        );

        var result = await handler.Handle(
            new ExternalLoginCommand("google", "id-tok", "Chrome", "10.0.0.2"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-mfa-ticket-1");
        result.Value.AccessToken.Should().BeNullOrEmpty();
        result.Value.RefreshToken.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task LockedOutUser_ShouldBeBlockedAcrossSudoRefreshAndHandoffFlows()
    {
        var userId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            Username = "locked.user",
            Email = "locked@scripe.test",
            PasswordHash = "pw-hash",
            IsActive = true,
            IsAccountActivated = true,
        };

        var userRepo = Substitute.For<IUserRepository>();
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(operationalUser);
        userRepo
            .GetByIdIgnoreFiltersAsync(userId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Pass!1234", "pw-hash").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.GetClaim("jti").Returns("sid-locked-1");

        var sudo = new SudoService(
            new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            ),
            userRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-locked-operationalUser-test-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity([new Claim("jti", "sid-locked-1")], "Test")
                    ),
                },
            }
        );

        // Mint valid Sudo ticket BEFORE account gets locked out.
        var elevated = await sudo.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "Pass!1234")
        );
        elevated.IsSuccess.Should().BeTrue();

        // Now lock out the user account!
        operationalUser.LockoutEnd = DateTime.UtcNow.AddMinutes(20);

        // 1. Sudo validation, status, verification, and passkey challenge MUST all block.
        var valAfterLock = await sudo.ValidateCurrentSessionElevationAsync(
            userId,
            elevated.Value.SudoToken
        );
        valAfterLock.IsValid.Should().BeFalse();
        valAfterLock.FailureCode.Should().Be("Identity.SudoRevokedOrExpired");
        (await sudo.GetStatusAsync(userId)).IsActive.Should().BeFalse();
        (
            await sudo.VerifyAndIssueAsync(
                userId,
                new VerifySudoRequest("password", Password: "Pass!1234")
            )
        )
            .IsFailure.Should()
            .BeTrue();
        (await sudo.BeginPasskeyChallengeAsync(userId)).IsFailure.Should().BeTrue();

        // 2. RefreshTokenCommandHandler MUST block locked-out user.
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => (string)c[0]);
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => (string)c[0]);
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        refreshRepo
            .GetByTokenAsync("rt-live", Arg.Any<CancellationToken>())
            .Returns(
                new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Token = "h",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                }
            );

        var refreshHandler = new RefreshTokenCommandHandler(
            refreshRepo,
            userRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            l,
            Substitute.For<IMapper>()
        );
        var refreshBlocked = await refreshHandler.Handle(
            new RefreshTokenCommand(
                "rt-live",
                "Chrome",
                "127.0.0.1",
                ExpectedPrincipalType: "user"
            ),
            CancellationToken.None
        );
        refreshBlocked.IsFailure.Should().BeTrue();
        refreshBlocked.Error.Code.Should().Be(ErrorCodes.AccountLocked);

        // 3. RedeemExternalAuthHandoffCommandHandler MUST block pre-issued login handoff for locked user.
        var jwtPayload = WebAuthnChallengeHelper.ToBase64Url(
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { sub = userId.ToString() }))
        );
        var syntheticJwt = $"eyJhbGciOiJIUzI1NiJ9.{jwtPayload}.sig";
        var bindingNonce = ExternalAuthTokenHash.NewToken();
        var handoffStore = Substitute.For<IExternalAuthHandoffStore>();
        handoffStore
            .ConsumeAsync("code-1", "state-1", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthHandoffConsumeResult(
                    ExternalAuthHandoffConsumeStatus.Succeeded,
                    new ExternalAuthHandoffTicket
                    {
                        State = "state-1",
                        Protocol = "oidc",
                        Purpose = ExternalAuthPurposes.Login,
                        PrincipalType = "user",
                        AccessToken = syntheticJwt,
                        RefreshToken = "rt-handoff",
                        ExpiresAt = DateTime.UtcNow.AddMinutes(30),
                        BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(bindingNonce),
                    }
                )
            );

        var handoffHandler = new RedeemExternalAuthHandoffCommandHandler(
            handoffStore,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            Microsoft.Extensions.Options.Options.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            l,
            userRepository: userRepo
        );
        var handoffBlocked = await handoffHandler.Handle(
            new RedeemExternalAuthHandoffCommand(
                "code-1",
                "state-1",
                BrowserBindingNonce: bindingNonce
            ),
            CancellationToken.None
        );
        handoffBlocked.IsFailure.Should().BeTrue();
        handoffBlocked.Error.Code.Should().Be(ErrorCodes.AccountLocked);
    }
}
