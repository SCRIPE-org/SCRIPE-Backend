using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class PhoneOtpLoginCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly ISmsSender _smsSender = Substitute.For<ISmsSender>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ITwoFactorPendingTicketService _twoFactorTickets =
        Substitute.For<ITwoFactorPendingTicketService>();
    private readonly ISecurityPolicyService _securityPolicyService =
        Substitute.For<ISecurityPolicyService>();

    private readonly RequestPhoneOtpLoginCommandHandler _requestHandler;
    private readonly VerifyPhoneOtpLoginCommandHandler _verifyHandler;

    public PhoneOtpLoginCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _securityPolicyService
            .GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(ci => new EffectiveSecurityPolicyDto(
                ci.Arg<Guid?>(),
                new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                new LockoutPolicyDto(5, 15),
                new MfaPolicyDto(false),
                new SessionPolicyDto(30, 7, 60, null),
                new VerificationPolicyDto(12, 10, 3, 30, 5, 60)
            ));

        _requestHandler = new RequestPhoneOtpLoginCommandHandler(
            _adminRepository,
            _otpService,
            _smsSender,
            _idEncryption,
            _securityPolicyService,
            Substitute.For<ILogger<RequestPhoneOtpLoginCommandHandler>>()
        );

        _verifyHandler = new VerifyPhoneOtpLoginCommandHandler(
            _adminRepository,
            _refreshTokenRepository,
            _otpService,
            _jwtService,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _subscriptionStatusProvider,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<VerifyPhoneOtpLoginCommandHandler>>(),
            _idEncryption,
            _twoFactorTickets
        );
    }

    private static TokenGenerationModel EmptyTokenData(Guid? tenantId = null) =>
        new(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: tenantId,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );

    [Fact]
    public async Task RequestOtp_ShouldReturnUniformAntiEnumerationResponse_ForValidAndThrottledAndUnknown()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "coach",
            Email = "coach@acme.test",
            PhoneNumber = "+15551234567",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };

        _idEncryption.TryDecrypt("enc-acme").Returns(tenantId);
        _adminRepository
            .GetByIdentifierForLoginAsync("coach@acme.test", tenantId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _otpService
            .CanSendOtpAsync(
                "coach@acme.test",
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpSendCheckResult(true));
        _otpService
            .GenerateOtpAsync(
                null,
                admin.Id,
                admin.Email,
                admin.PhoneNumber,
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns("123456");

        var sentResult = await _requestHandler.Handle(
            new RequestPhoneOtpLoginCommand("coach@acme.test", "enc-acme"),
            CancellationToken.None
        );

        // Throttled case
        _otpService
            .CanSendOtpAsync(
                "coach@acme.test",
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpSendCheckResult(false, "Too many attempts", 300, 0));

        var throttledResult = await _requestHandler.Handle(
            new RequestPhoneOtpLoginCommand("coach@acme.test", "enc-acme"),
            CancellationToken.None
        );

        // Unknown / malformed tenant case
        _idEncryption.TryDecrypt("bad-tenant").Returns((Guid?)null);
        var unknownResult = await _requestHandler.Handle(
            new RequestPhoneOtpLoginCommand("nobody@acme.test", "bad-tenant"),
            CancellationToken.None
        );

        sentResult.IsSuccess.Should().BeTrue();
        sentResult.Value.Sent.Should().BeTrue();
        sentResult.Value.MaskedPhone.Should().BeNull();
        sentResult.Value.Error.Should().BeNull();

        // All three responses are byte-for-byte identical (no existence or throttle oracle).
        throttledResult.Value.Should().Be(sentResult.Value);
        unknownResult.Value.Should().Be(sentResult.Value);

        await _smsSender
            .Received(1)
            .SendSmsAsync(
                "+15551234567",
                Arg.Is<string>(m => m.Contains("123456") && m.Contains("12 minutes")),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtp_ShouldReturnRequires2FAWithPendingTicket_WhenAdminHasTwoFactorEnabled()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "mfa-phone",
            Email = "mfa@acme.test",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
        };

        _idEncryption.TryDecrypt("enc-acme").Returns(tenantId);
        _adminRepository
            .GetByIdentifierForLoginAsync("mfa@acme.test", tenantId, Arg.Any<CancellationToken>())
            .Returns(admin);
        _otpService
            .VerifyOtpAsync(
                admin.Email,
                "654321",
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));
        _twoFactorTickets
            .IssueAsync(admin.Id, "phone-otp", true, Arg.Any<CancellationToken>())
            .Returns("pending-2fa-ticket-otp");

        var result = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand(
                "mfa@acme.test",
                "654321",
                "enc-acme",
                "iPhone",
                "127.0.0.1",
                StaySignedIn: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-2fa-ticket-otp");
        result.Value.StaySignedIn.Should().BeTrue();
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();

        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task VerifyOtp_ShouldRejectLockedAccount_BeforeVerifyingOtp()
    {
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "locked-otp",
            Email = "locked@example.test",
            IsActive = true,
            IsAccountActivated = true,
            LockoutEnd = DateTime.UtcNow.AddMinutes(15),
        };
        _adminRepository
            .FindByIdentifierAcrossTenantsAsync("locked@example.test", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });

        var result = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand(
                "locked@example.test",
                "111111",
                null,
                "Web",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        result.Error.Message.Should().Be("auth.accountLocked");

        await _otpService
            .DidNotReceiveWithAnyArgs()
            .VerifyOtpAsync(default!, default!, default, default);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task VerifyOtp_ShouldRejectReplay_AndRejectUndecryptableTenantId()
    {
        var rawGuid = Guid.NewGuid().ToString();
        _idEncryption.TryDecrypt(rawGuid).Returns((Guid?)null);

        var badTenant = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand("user@example.test", "123456", rawGuid, null, null),
            CancellationToken.None
        );
        badTenant.IsSuccess.Should().BeFalse();
        badTenant.Error.Type.Should().Be(ErrorType.Validation);
        badTenant.Error.Code.Should().Be(ErrorCodes.InvalidId);

        // Single-use replay: first call consumes OTP, second call gets IsValid = false from IOtpService.
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "single-use",
            Email = "single@example.test",
            IsActive = true,
            IsAccountActivated = true,
        };
        _adminRepository
            .FindByIdentifierAcrossTenantsAsync("single@example.test", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });
        _adminRepository.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService.ExtractTokenData(admin).Returns(EmptyTokenData());
        _jwtService
            .GenerateAdminToken(admin.Id, admin.Username, null, "", false)
            .Returns("otp-access");
        _jwtService.GenerateRefreshToken().Returns("otp-refresh");
        _otpService
            .VerifyOtpAsync(
                admin.Email,
                "999888",
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OtpVerificationResult(true),
                new OtpVerificationResult(false, "Verification code has already been used", 0)
            );

        var first = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand(
                "single@example.test",
                "999888",
                null,
                "Web",
                "127.0.0.1"
            ),
            CancellationToken.None
        );
        var replay = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand(
                "single@example.test",
                "999888",
                null,
                "Web",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        first.Value.AccessToken.Should().Be("otp-access");
        replay.IsSuccess.Should().BeFalse();
        replay.Error.Message.Should().Be("auth.invalidOtp");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyOtp_MultiWorkspace_ShouldPeekWithoutConsuming_AndEncryptWorkspaceTenantIds()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminA = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "shared",
            Email = "shared@example.test",
            TenantId = tenantA,
            Tenant = new Tenant
            {
                Id = tenantA,
                Code = "T1",
                Name = "Tenant 1",
            },
            IsActive = true,
            IsAccountActivated = true,
        };
        var adminB = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "shared",
            Email = "shared@example.test",
            TenantId = tenantB,
            Tenant = new Tenant
            {
                Id = tenantB,
                Code = "T2",
                Name = "Tenant 2",
            },
            IsActive = true,
            IsAccountActivated = true,
        };

        _adminRepository
            .FindByIdentifierAcrossTenantsAsync("shared@example.test", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { adminA, adminB });
        _otpService
            .PeekOtpAsync(
                "shared@example.test",
                "222333",
                OtpPurpose.PhoneOtpLogin,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));
        _idEncryption.Encrypt(tenantA).Returns("enc-t1");
        _idEncryption.Encrypt(tenantB).Returns("enc-t2");

        var picker = await _verifyHandler.Handle(
            new VerifyPhoneOtpLoginCommand(
                "shared@example.test",
                "222333",
                null,
                "Web",
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        picker.IsSuccess.Should().BeTrue();
        picker.Value.RequiresWorkspaceSelection.Should().BeTrue();
        picker.Value.AvailableWorkspaces.Should().HaveCount(2);
        picker.Value.AvailableWorkspaces![0].TenantId.Should().Be("enc-t1");
        picker.Value.AvailableWorkspaces![1].TenantId.Should().Be("enc-t2");
        await _otpService
            .DidNotReceiveWithAnyArgs()
            .VerifyOtpAsync(default!, default!, default, default);
    }
}
