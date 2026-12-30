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
/// and the "never both UserId and CustomerAccountId" invariant.
/// </summary>
public sealed class AuthenticateExternalSamlUserCommandHandlerTests
{
    private const string Subject = "name-id-123";
    private const string Email = "alice@corp.example";

    private readonly IExternalLoginRepository _logins = Substitute.For<IExternalLoginRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _customerAccounts =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRefreshTokenRepository _refreshTokens =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwt = Substitute.For<IJwtService>();
    private readonly IExternalUserSessionService _userSessions =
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
            EnabledForOperationalUsers = true,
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
            _users,
            _customerAccounts,
            _refreshTokens,
            _jwt,
            _userSessions,
            _tickets,
            _unitOfWork,
            _providers,
            _l
        );
    }

    private static global::Identity.Domain.Entities.User NewUser(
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

    private static CustomerAccount NewCustomerAccount(Guid tenantId, bool twoFactor = false) =>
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

    private ExternalLogin GivenLinkedUser(global::Identity.Domain.Entities.User operationalUser)
    {
        var login = new ExternalLogin
        {
            Id = Guid.NewGuid(),
            UserId = operationalUser.Id,
            IdentityProviderId = _provider.Id,
            ProviderName = "corp-saml",
            ProviderKey = Subject,
        };
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([login]);
        _users
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        return login;
    }

    private void GivenSessionSuccess(Guid userId)
    {
        _userSessions
            .CompleteLoginAsync(
                userId,
                Arg.Is("saml"),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Is(false),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalUserLoginOutcome(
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
        var operationalUser = NewUser();
        var login = GivenLinkedUser(operationalUser);
        GivenSessionSuccess(operationalUser.Id);

        // Even if assertion email does not match any user, (IdentityProviderId, ProviderKey) wins first.
        var command = LoginCommand(mfaSatisfied: true) with { Email = "changed@corp.example" };
        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("jwt-access");
        result.Value.RefreshToken.Should().Be("refresh-token");
        result.Value.EditionName.Should().Be("Enterprise");
        await _userSessions
            .Received(1)
            .CompleteLoginAsync(
                operationalUser.Id,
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
        await _users
            .DidNotReceive()
            .GetByEmailAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_LockedOrSuspendedUserFailureFromSessionService_DoesNotAutoLink()
    {
        var operationalUser = NewUser();
        _users.GetByEmailAsync(Email, null, Arg.Any<CancellationToken>()).Returns(operationalUser);
        _userSessions
            .CompleteLoginAsync(
                operationalUser.Id,
                Arg.Is("saml"),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Is(false),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<ExternalUserLoginOutcome>(
                    Error.Unauthorized(ErrorCodes.AccountLocked, "auth.accountLocked")
                )
            );

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Login_TenantProviderLinkedToOtherTenantUser_IsRejectedBeforeSession()
    {
        var providerTenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        _provider.TenantId = providerTenant;

        var operationalUser = NewUser(otherTenant);
        GivenLinkedUser(operationalUser);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidCredentials);
        await _userSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Login_UserAlreadyBoundToDifferentSubject_IsBlockedAsSubjectSwap()
    {
        var operationalUser = NewUser();
        _users.GetByEmailAsync(Email, null, Arg.Any<CancellationToken>()).Returns(operationalUser);
        _logins
            .GetByUserAndIdentityProviderAsync(
                operationalUser.Id,
                _provider.Id,
                "corp-saml",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    UserId = operationalUser.Id,
                    IdentityProviderId = _provider.Id,
                    ProviderName = "corp-saml",
                    ProviderKey = "the-original-subject",
                }
            );

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_SUBJECT_MISMATCH");
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _userSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Login_Requires2FAOutcome_PropagatesPendingTokenWithNoTokens()
    {
        var operationalUser = NewUser(twoFactor: true);
        GivenLinkedUser(operationalUser);
        _userSessions
            .CompleteLoginAsync(
                operationalUser.Id,
                "saml",
                false,
                false,
                false,
                "10.0.0.1",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalUserLoginOutcome(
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
        var operationalUser = NewUser(tenantId);
        _users
            .GetByEmailAsync(Email, tenantId, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        GivenSessionSuccess(operationalUser.Id);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _logins
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(l =>
                    l.UserId == operationalUser.Id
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
        await _users
            .DidNotReceive()
            .GetByEmailAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_UserWith2FAAndNoIdpMfa_IssuesUserPendingTicketWithNoTokens()
    {
        var tenantId = Guid.NewGuid();
        _provider.TenantId = tenantId;
        var customerAccount = NewCustomerAccount(tenantId, twoFactor: true);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccount.Id,
                    ProviderKey = Subject,
                },
            ]);
        _customerAccounts
            .GetByIdTrackedWithTenantAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _tickets
            .IssueForCustomerAccountAsync(
                customerAccount.Id,
                "saml",
                false,
                Arg.Any<CancellationToken>()
            )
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
        var customerAccount = NewCustomerAccount(tenantId);
        customerAccount.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccount.Id,
                    ProviderKey = Subject,
                },
            ]);
        _customerAccounts
            .GetByIdTrackedWithTenantAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var result = await _handler.Handle(LoginCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        _jwt.DidNotReceiveWithAnyArgs().GenerateCustomerAccountToken(default, default!);
    }

    [Fact]
    public async Task Link_AttachesIdentityToTicketUserAndIssuesNoTokens()
    {
        var tenantId = Guid.NewGuid();
        _provider.TenantId = tenantId;
        var operationalUser = NewUser(tenantId);
        _users
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkUserId = operationalUser.Id,
            LinkTenantId = tenantId,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Linked.Should().BeTrue();
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();
        await _userSessions
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
        await _logins
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(l =>
                    l.UserId == operationalUser.Id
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
        var operationalUser = NewUser();
        _users
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _logins
            .ListByIdentityProviderAndKeyAsync(_provider.Id, Subject, Arg.Any<CancellationToken>())
            .Returns([new ExternalLogin { UserId = Guid.NewGuid(), ProviderKey = Subject }]);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkUserId = operationalUser.Id,
            LinkTenantId = null,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_IDENTITY_LINKED_ELSEWHERE");
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Link_UserAlreadyHasDifferentKeyForProvider_Fails()
    {
        var operationalUser = NewUser();
        _users
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _logins
            .GetByUserAndIdentityProviderAsync(
                operationalUser.Id,
                _provider.Id,
                "corp-saml",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin { UserId = operationalUser.Id, ProviderKey = "someone-else" }
            );

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkUserId = operationalUser.Id,
            LinkTenantId = null,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SSO_SUBJECT_MISMATCH");
    }

    [Fact]
    public async Task Link_TicketTenantDiffersFromUserTenant_Fails()
    {
        var operationalUser = NewUser(Guid.NewGuid());
        _users
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);

        var command = LoginCommand() with
        {
            Purpose = ExternalAuthPurposes.Link,
            LinkUserId = operationalUser.Id,
            LinkTenantId = Guid.NewGuid(),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _logins.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
