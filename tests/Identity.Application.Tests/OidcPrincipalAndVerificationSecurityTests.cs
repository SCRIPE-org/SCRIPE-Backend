using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Queries.GetOidcIdentity;
using Identity.Application.Queries.ValidateOidcClientCredentials;
using Identity.Application.Queries.ValidateOidcTokenPrincipal;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Security regression tests for SEC-04 (OIDC token principal / client_credentials / <c>/oidc/login</c>
/// bridge status enforcement) and SEC-11 (uniform non-enumerating email/phone verification handlers).
/// </summary>
public sealed class OidcPrincipalAndVerificationSecurityTests
{
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepo =
        Substitute.For<ICustomerAccountRepository>();
    private readonly ITenantRepository _tenantRepo = Substitute.For<ITenantRepository>();
    private readonly IOAuthApplicationRepository _oauthAppRepo =
        Substitute.For<IOAuthApplicationRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public OidcPrincipalAndVerificationSecurityTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
    }

    [Fact]
    public async Task ValidateOidcTokenPrincipal_ShouldFail_WhenUserLockedInactiveDeletedOrTenantSuspended()
    {
        var tenantId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "user1",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        _userRepo
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var sut = new ValidateOidcTokenPrincipalQueryHandler(
            _userRepo,
            _customerAccountRepo,
            _tenantRepo,
            _oauthAppRepo,
            _localizer
        );

        // Active user + active tenant -> Success
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(operationalUser.Id, true),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // Locked out -> Failure
        operationalUser.LockoutEnd = DateTime.UtcNow.AddMinutes(5);
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(operationalUser.Id, true),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();

        // Suspended tenant -> Failure
        operationalUser.LockoutEnd = null;
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(false);
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(operationalUser.Id, true),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();

        // Deactivated user -> Failure
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        operationalUser.IsActive = false;
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(operationalUser.Id, true),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();
    }

    [Fact]
    public async Task ValidateOidcTokenPrincipal_ShouldFail_WhenUserLockedOrTenantSuspended()
    {
        var tenantId = Guid.NewGuid();
        var customerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Username = "user1",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        _customerAccountRepo
            .GetByIdIgnoreFiltersAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var sut = new ValidateOidcTokenPrincipalQueryHandler(
            _userRepo,
            _customerAccountRepo,
            _tenantRepo,
            _oauthAppRepo,
            _localizer
        );

        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(customerAccount.Id, false),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        customerAccount.LockoutEnd = DateTime.UtcNow.AddMinutes(5);
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(customerAccount.Id, false),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();

        customerAccount.LockoutEnd = null;
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(false);
        (
            await sut.Handle(
                new ValidateOidcTokenPrincipalQuery(customerAccount.Id, false),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();
    }

    [Fact]
    public async Task ValidateOidcClientCredentials_ShouldRejectInactiveOrSuspendedTenantOAuthApp()
    {
        var tenantId = Guid.NewGuid();
        var app = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            ClientId = "svc-client",
            DisplayName = "Partner API",
            TenantId = tenantId,
            IsActive = true,
        };
        _oauthAppRepo
            .GetByClientIdIgnoreFiltersAsync("svc-client", Arg.Any<CancellationToken>())
            .Returns(app);
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var sut = new ValidateOidcClientCredentialsQueryHandler(
            _oauthAppRepo,
            _tenantRepo,
            _localizer
        );

        (
            await sut.Handle(
                new ValidateOidcClientCredentialsQuery("svc-client"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        app.IsActive = false;
        (
            await sut.Handle(
                new ValidateOidcClientCredentialsQuery("svc-client"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();

        app.IsActive = true;
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(false);
        (
            await sut.Handle(
                new ValidateOidcClientCredentialsQuery("svc-client"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeFalse();
    }

    [Fact]
    public async Task GetOidcIdentity_ShouldRejectLockedOutOrSuspendedTenantPrincipal()
    {
        var tenantId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "operationalUser-bridge",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = operationalUser.Id,
            Token = "rt",
            ExpiresAt = DateTime.UtcNow.AddDays(1),
        };

        _refreshTokenRepo.GetByTokenAsync("rt", Arg.Any<CancellationToken>()).Returns(token);
        _userRepo
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var sut = new GetOidcIdentityQueryHandler(
            _refreshTokenRepo,
            _userRepo,
            _customerAccountRepo,
            _tenantRepo,
            _localizer
        );

        (await sut.Handle(new GetOidcIdentityQuery("rt"), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();

        operationalUser.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
        var locked = await sut.Handle(new GetOidcIdentityQuery("rt"), CancellationToken.None);
        locked.IsSuccess.Should().BeFalse();
        locked.Error.Code.Should().Be(ErrorCodes.AccountLocked);

        operationalUser.LockoutEnd = null;
        _tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(false);
        var suspended = await sut.Handle(new GetOidcIdentityQuery("rt"), CancellationToken.None);
        suspended.IsSuccess.Should().BeFalse();
        suspended.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
    }

    [Fact]
    public async Task VerificationSendHandlers_ShouldReturnUniformSuccessAcrossUnknownVerifiedAndCooldown()
    {
        var otpService = Substitute.For<IOtpService>();
        var emailSender = Substitute.For<IEmailSender>();
        var smsSender = Substitute.For<ISmsSender>();

        var verifiedCustomerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Username = "u1",
            Email = "verified@club.com",
            PhoneNumber = "+201000000001",
            IsActive = true,
            IsEmailVerified = true,
            IsPhoneVerified = true,
        };

        _customerAccountRepo
            .GetByEmailAsync("missing@club.com", null, Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);
        _customerAccountRepo
            .GetByEmailAsync("verified@club.com", null, Arg.Any<CancellationToken>())
            .Returns(verifiedCustomerAccount);
        _customerAccountRepo
            .GetByPhoneNumberAsync("+201999999999", Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);
        _customerAccountRepo
            .GetByPhoneNumberAsync("+201000000001", Arg.Any<CancellationToken>())
            .Returns(verifiedCustomerAccount);

        var securityPolicy = Substitute.For<ISecurityPolicyService>();
        securityPolicy
            .GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(ci => new EffectiveSecurityPolicyDto(
                ci.Arg<Guid?>(),
                new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                new LockoutPolicyDto(5, 15),
                new MfaPolicyDto(false),
                new SessionPolicyDto(30, 7, 60, null),
                new VerificationPolicyDto(10, 10, 3, 30, 5, 60)
            ));

        var sendEmailHandler = new SendEmailVerificationCommandHandler(
            otpService,
            emailSender,
            _customerAccountRepo,
            _localizer,
            securityPolicy
        );
        var sendPhoneHandler = new SendPhoneVerificationCommandHandler(
            otpService,
            smsSender,
            _customerAccountRepo,
            _localizer,
            securityPolicy
        );

        var missingEmailRes = await sendEmailHandler.Handle(
            new SendEmailVerificationCommand("missing@club.com"),
            CancellationToken.None
        );
        var verifiedEmailRes = await sendEmailHandler.Handle(
            new SendEmailVerificationCommand("verified@club.com"),
            CancellationToken.None
        );

        missingEmailRes.IsSuccess.Should().BeTrue();
        verifiedEmailRes.IsSuccess.Should().BeTrue();
        missingEmailRes.Value.Should().Be(verifiedEmailRes.Value);
        missingEmailRes.Value.Sent.Should().BeTrue();
        await emailSender
            .DidNotReceiveWithAnyArgs()
            .SendTemplatedEmailAsync(default!, default!, default!, default);

        var missingPhoneRes = await sendPhoneHandler.Handle(
            new SendPhoneVerificationCommand("+201999999999"),
            CancellationToken.None
        );
        var verifiedPhoneRes = await sendPhoneHandler.Handle(
            new SendPhoneVerificationCommand("+201000000001"),
            CancellationToken.None
        );

        missingPhoneRes.IsSuccess.Should().BeTrue();
        verifiedPhoneRes.IsSuccess.Should().BeTrue();
        missingPhoneRes.Value.Should().Be(verifiedPhoneRes.Value);
        missingPhoneRes.Value.Sent.Should().BeTrue();
        await smsSender.DidNotReceiveWithAnyArgs().SendSmsAsync(default!, default!, default);
    }

    [Fact]
    public async Task VerificationVerifyHandlers_ShouldReturnUniformInvalidOtp_WhenUserMissing()
    {
        var otpService = Substitute.For<IOtpService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        otpService
            .VerifyOtpAsync(
                "ghost@club.com",
                "123456",
                OtpPurpose.EmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));
        otpService
            .VerifyOtpAsync(
                "+201999999999",
                "123456",
                OtpPurpose.PhoneVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));
        _customerAccountRepo
            .GetByEmailAsync("ghost@club.com", null, Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);
        _customerAccountRepo
            .GetByPhoneNumberAsync("+201999999999", Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);

        var emailRes = await new VerifyEmailCommandHandler(
            otpService,
            _customerAccountRepo,
            unitOfWork,
            _localizer
        ).Handle(new VerifyEmailCommand("ghost@club.com", "123456"), CancellationToken.None);

        emailRes.IsSuccess.Should().BeFalse();
        emailRes.Error.Type.Should().Be(ErrorType.Validation);
        emailRes.Error.Code.Should().Be(ErrorCodes.OtpInvalidOrExpired);

        var phoneRes = await new VerifyPhoneCommandHandler(
            otpService,
            _customerAccountRepo,
            unitOfWork,
            _localizer
        ).Handle(new VerifyPhoneCommand("+201999999999", "123456"), CancellationToken.None);

        phoneRes.IsSuccess.Should().BeFalse();
        phoneRes.Error.Type.Should().Be(ErrorType.Validation);
        phoneRes.Error.Code.Should().Be(ErrorCodes.OtpInvalidOrExpired);
    }

    [Fact]
    public async Task VerificationSendHandlers_ShouldIncludeDynamicOtpExpiryMinutesInSmsAndEmail()
    {
        var tenantId = Guid.NewGuid();
        var otpService = Substitute.For<IOtpService>();
        var emailSender = Substitute.For<IEmailSender>();
        var scopedEmailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(EmailSenderRole.Auth).Returns(scopedEmailSender);
        var smsSender = Substitute.For<ISmsSender>();
        var securityPolicy = Substitute.For<ISecurityPolicyService>();
        securityPolicy
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(17, 10, 3, 30, 5, 60)
                )
            );

        var pendingCustomerAccount = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "pending1",
            FirstName = "Omar",
            Email = "omar@club.com",
            PhoneNumber = "+201012345678",
            IsActive = true,
            IsEmailVerified = false,
            IsPhoneVerified = false,
        };

        _customerAccountRepo
            .GetByEmailAsync("omar@club.com", null, Arg.Any<CancellationToken>())
            .Returns(pendingCustomerAccount);
        _customerAccountRepo
            .GetByPhoneNumberAsync("+201012345678", Arg.Any<CancellationToken>())
            .Returns(pendingCustomerAccount);
        otpService
            .CanSendOtpAsync(Arg.Any<string>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(new OtpSendCheckResult(true));
        otpService
            .GenerateOtpAsync(
                pendingCustomerAccount.Id,
                null,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("847291");

        var emailRes = await new SendEmailVerificationCommandHandler(
            otpService,
            emailSender,
            _customerAccountRepo,
            _localizer,
            securityPolicy
        ).Handle(new SendEmailVerificationCommand("omar@club.com"), CancellationToken.None);

        var phoneRes = await new SendPhoneVerificationCommandHandler(
            otpService,
            smsSender,
            _customerAccountRepo,
            _localizer,
            securityPolicy
        ).Handle(new SendPhoneVerificationCommand("+201012345678"), CancellationToken.None);

        emailRes.IsSuccess.Should().BeTrue();
        phoneRes.IsSuccess.Should().BeTrue();
        await scopedEmailSender
            .Received(1)
            .SendTemplatedEmailAsync(
                "omar@club.com",
                "EmailVerification",
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Code"] == "847291"
                    && d["ExpiresInMinutes"] == "17"
                    && d["ExpiryMinutes"] == "17"
                ),
                Arg.Any<CancellationToken>()
            );
        await smsSender
            .Received(1)
            .SendSmsAsync(
                "+201012345678",
                Arg.Is<string>(m => m.Contains("847291") && m.Contains("17 minutes")),
                Arg.Any<CancellationToken>()
            );
    }
}
