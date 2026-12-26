using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Security tests for the SAML SP login / link handler: (IdentityProviderId, ProviderKey) priority, subject-swap takeover
/// guard, shared <see cref="IExternalUserSessionService"/> hybrid MFA delegation, link-ticket semantics, end-user 2FA/lockout
/// and the "never both AdminId and UserId" invariant.
/// </summary>
public sealed class AuthenticateExternalSamlUserCommandHandlerTests
{
    private const string Subject = "name-id-123";
    private const string Email = "alice@corp.example";

    private readonly IExternalLoginRepository _logins = Substitute.For<IExternalLoginRepository>();
    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _users =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshTokens =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwt = Substitute.For<IJwtService>();
    private readonly IExternalUserSessionService _adminSessions =
        Substitute.For<IExternalUserSessionService>();
    private readonly ITwoFactorPendingTicketService _tickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdentityProviderRepository _providers =
        Substitute.For<IIdentityProviderRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly IdentityProvider _provider;
    private readonly AuthenticateExternalSamlUserCommandHandler _handler;

    public AuthenticateExternalSamlUserCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        _provider = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Corp SAML",
            Slug = "corp-saml",
            Protocol = "saml",
            IsActive = true,
            EnabledForAdmins = true,
            EnabledForCustomerAccounts = true,
            TrustIdpMfa = false,
        };
        _providers.GetByIdAsync(_provider.Id, Arg.Any<CancellationToken>()).Returns(_provider);

        _logins
            .ListByIdentityProviderAndKeyAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<ExternalLogin>());
        _logins
            .ListLegacyBySlugAndKeyAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<ExternalLogin>());

        _handler = new AuthenticateExternalSamlUserCommandHandler(
            _logins,
            _admins,
            _users,
            _refreshTokens,
            _jwt,
            _adminSessions,
            _tickets,
            _unitOfWork,
            _providers,
            _l
        );
    }

    private static global::Identity.Domain.Entities.User NewAdmin(
        Guid? tenantId = null,
        bool twoFactor = false
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Username = "alice",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = twoFactor,
        };

    private static CustomerAccount NewUser(Guid tenantId, bool twoFactor = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            Username = "alice-user",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = twoFactor,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "T",
                Name = "T",
                IsActive = true,
            },
        };

    private AuthenticateExternalSamlUserCommand LoginCommand(bool mfaSatisfied = false) =>
        new(_provider.Id, Subject, Email, "Alice", "10.0.0.1", MfaSatisfied: mfaSatisfied);

    private ExternalLogin GivenLinkedAdmin(global::Identity.Domain.Entities.User admin)
    {
        var login = new ExternalLogin
        {
            Id = Guid.NewGuid(),
            UserId = admin.Id,
            IdentityProviderId = _provider.Id,
            ProviderName = "corp-saml",
            ProviderKey = Subject,
        };
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([login]);
        _admins.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        return login;
    }

    private void GivenSessionSuccess(Guid adminId)
    {
        _adminSessions
            .CompleteLoginAsync(
                adminId,
                Arg.Is("saml"),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Is(false),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalAdminLoginOutcome(
                        Requires2FA: false,
                        TwoFactorPendingToken: null,
                        AccessToken: "jwt-access",
                        RefreshToken: "refresh-token",
                        ExpiresAt: DateTime.UtcNow.AddHours(1),
                        MustChangePassword: false,
                        StaySignedIn: false,
                        SubscriptionStatus: "Active",
                        GracePhase: null,
                        EditionName: "Enterprise"
                    )
                )
            );
    }

    [Fact]
    public async Task Login_ExistingIdpKeyLink_ResolvesFirstMarksUsedAndCompletesSession()
    {
        var admin = NewAdmin();
        var login = GivenLinkedAdmin(admin);
        GivenSessionSuccess(admin.Id);

        // Even if assertion email does not match any admin, (IdentityProviderId, ProviderKey) wins first.
        var command = LoginCommand(mfaSatisfied: true) with
        {
            Email = "changed@corp.example",
        };
        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("jwt-access");
        result.Value.RefreshToken.Should().Be("refresh-token");
        result.Value.EditionName.Should().Be("Enterprise");
        await _adminSessions
            .Received(1)
            .CompleteLoginAsync(
                admin.Id,
                "saml",
                false,
                true,
                false,
                "10.0.0.1",
                Arg.Any<CancellationToken>()
            );
        await _logins
            .Received(1)
            .MarkUsedAsync(
                login.Id,
                _provider.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _admins
            .DidNotReceive()
            .GetByEmailAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_LockedOrSuspendedAdminFailureFromSessionService_DoesNotAutoLink()
    {
        var admin = NewAdmin();
        _admins.GetByEmailAsync(Email, null, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSessions
            .CompleteLoginAsync(
                admin.Id,
                Arg.Is("saml"),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Is(false),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<ExternalAdminLoginOutcome>(
                    Error.Unauthorized(ErrorCodes.AccountLocked, "auth.accountLocked")
                )
            );

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Login_TenantProviderLinkedToOtherTenantAdmin_IsRejectedBeforeSession()
    {
        var providerTenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        _provider.TenantId = providerTenant;

        var admin = NewAdmin(otherTenant);
        GivenLinkedAdmin(admin);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await _adminSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Login_AdminAlreadyBoundToDifferentSubject_IsBlockedAsSubjectSwap()
    {
        var admin = NewAdmin();
        _admins.GetByEmailAsync(Email, null, Arg.Any<CancellationToken>()).Returns(admin);
        _logins
            .GetByAdminAndIdentityProviderAsync(
                admin.Id,
                _provider.Id,
                "corp-saml",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    UserId = admin.Id,
                    IdentityProviderId = _provider.Id,
                    ProviderName = "corp-saml",
                    ProviderKey = "the-original-subject",
                }
            );

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_SUBJECT_MISMATCH");
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _adminSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Login_Requires2FAOutcome_PropagatesPendingTokenWithNoTokens()
    {
        var admin = NewAdmin(twoFactor: true);
        GivenLinkedAdmin(admin);
        _adminSessions
            .CompleteLoginAsync(
                admin.Id,
                "saml",
                false,
                false,
                false,
                "10.0.0.1",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalAdminLoginOutcome(
                        Requires2FA: true,
                        TwoFactorPendingToken: "pending-token",
                        AccessToken: string.Empty,
                        RefreshToken: string.Empty,
                        ExpiresAt: DateTime.MinValue,
                        MustChangePassword: false,
                        StaySignedIn: false,
                        SubscriptionStatus: null,
                        GracePhase: null,
                        EditionName: null
                    )
                )
            );

        var result = await _handler.Handle(
            LoginCommand(mfaSatisfied: false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-token");
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
    }

    [Fact]
    public async Task Login_AutoLinkByEmail_StoresSlugProviderIdAndNeverBothOwners()
    {
        var tenantId = Guid.NewGuid();
        _provider.TenantId = tenantId;
        var admin = NewAdmin(tenantId);
        _admins.GetByEmailAsync(Email, tenantId, Arg.Any<CancellationToken>()).Returns(admin);
        GivenSessionSuccess(admin.Id);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _logins
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(l =>
                    l.UserId == admin.Id
                    && l.CustomerAccountId == null
                    && l.ProviderName == "corp-saml"
                    && l.IdentityProviderId == _provider.Id
                    && l.ProviderKey == Subject
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Login_AssertionWithoutEmail_NeverAutoLinks()
    {
        var command = LoginCommand() with { Email = string.Empty };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NO_LINKED_ACCOUNT");
        await _admins
            .DidNotReceive()
            .GetByEmailAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_UserWith2FAAndNoIdpMfa_IssuesUserPendingTicketWithNoTokens()
    {
        var tenantId = Guid.NewGuid();
        _provider.TenantId = tenantId;
        var user = NewUser(tenantId, twoFactor: true);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = user.Id,
                    ProviderKey = Subject,
                },
            ]);
        _users.GetByIdTrackedWithTenantAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _tickets
            .IssueForCustomerAccountAsync(user.Id, "saml", false, Arg.Any<CancellationToken>())
            .Returns("user-2fa-ticket");

        var result = await _handler.Handle(
            LoginCommand(mfaSatisfied: false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Type.Should().Be("customer_account");
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("user-2fa-ticket");
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
        _jwt.DidNotReceiveWithAnyArgs().GenerateCustomerAccountToken(default, default!);
    }

    [Fact]
    public async Task Login_LockedUser_IsRejected()
    {
        var tenantId = Guid.NewGuid();
        var user = NewUser(tenantId);
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = user.Id,
                    ProviderKey = Subject,
                },
            ]);
        _users.GetByIdTrackedWithTenantAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        _jwt.DidNotReceiveWithAnyArgs().GenerateCustomerAccountToken(default, default!);
    }

    [Fact]
    public async Task Link_AttachesIdentityToTicketAdminAndIssuesNoTokens()
    {
        var tenantId = Guid.NewGuid();
        _provider.TenantId = tenantId;
        var admin = NewAdmin(tenantId);
        _admins.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkAdminId = admin.Id,
            LinkTenantId = tenantId,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Linked.Should().BeTrue();
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
        await _adminSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
        await _logins
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(l =>
                    l.UserId == admin.Id
                    && l.CustomerAccountId == null
                    && l.ProviderName == "corp-saml"
                    && l.IdentityProviderId == _provider.Id
                    && l.ProviderKey == Subject
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Link_SubjectAlreadyLinkedToAnotherAccount_Fails()
    {
        var admin = NewAdmin();
        _admins.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([new ExternalLogin { UserId = Guid.NewGuid(), ProviderKey = Subject }]);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkAdminId = admin.Id,
            LinkTenantId = null,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_IDENTITY_LINKED_ELSEWHERE");
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Link_AdminAlreadyHasDifferentKeyForProvider_Fails()
    {
        var admin = NewAdmin();
        _admins.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _logins
            .GetByAdminAndIdentityProviderAsync(
                admin.Id,
                _provider.Id,
                "corp-saml",
                Arg.Any<CancellationToken>()
            )
            .Returns(new ExternalLogin { UserId = admin.Id, ProviderKey = "someone-else" });

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkAdminId = admin.Id,
            LinkTenantId = null,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_SUBJECT_MISMATCH");
    }

    [Fact]
    public async Task Link_TicketTenantDiffersFromAdminTenant_Fails()
    {
        var admin = NewAdmin(Guid.NewGuid());
        _admins.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkAdminId = admin.Id,
            LinkTenantId = Guid.NewGuid(),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
