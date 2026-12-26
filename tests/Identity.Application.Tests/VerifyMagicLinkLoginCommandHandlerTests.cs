using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class VerifyMagicLinkLoginCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserSecurityService _adminSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ITwoFactorPendingTicketService _twoFactorTickets =
        Substitute.For<ITwoFactorPendingTicketService>();

    private readonly VerifyMagicLinkLoginCommandHandler _handler;

    public VerifyMagicLinkLoginCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        _handler = new VerifyMagicLinkLoginCommandHandler(
            _adminRepository,
            _refreshTokenRepository,
            _jwtService,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _idEncryption,
            _localizer,
            _mapper,
            _twoFactorTickets
        );
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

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

    /// <summary>
    /// Regression test for SF-2: magic-link login must not issue a session for an admin who
    /// has 2FA enabled — it returns Requires2FA + a single-use TwoFactorPendingToken (source
    /// "magic-link") with empty access/refresh tokens while atomically consuming the link.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReturnRequires2FAWithPendingTicket_AndNotIssueTokens_WhenAdminHasTwoFactorEnabled()
    {
        const string rawToken = "raw-magic-link-token";
        var tokenHash = HashToken(rawToken);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "mfa-admin",
            Email = "mfa-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });
        _adminRepository
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(1);
        _twoFactorTickets
            .IssueAsync(admin.Id, "magic-link", true, Arg.Any<CancellationToken>())
            .Returns("pending-2fa-ticket-magic");

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(
                rawToken,
                null,
                "TestDevice",
                "127.0.0.1",
                StaySignedIn: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-2fa-ticket-magic");
        result.Value.StaySignedIn.Should().BeTrue();
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();

        await _adminRepository
            .Received(1)
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>());
        await _twoFactorTickets
            .Received(1)
            .IssueAsync(admin.Id, "magic-link", true, Arg.Any<CancellationToken>());
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldRejectLockedAccount_WithoutConsumingLink()
    {
        const string rawToken = "locked-magic-link-token";
        var tokenHash = HashToken(rawToken);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "locked-admin",
            Email = "locked-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            LockoutEnd = DateTime.UtcNow.AddMinutes(10),
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken, null, "TestDevice", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountLocked);
        result.Error.Message.Should().Be("auth.accountLocked");

        await _adminRepository
            .DidNotReceive()
            .TryConsumeMagicLinkTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRejectReplay_WhenAtomicConsumeReturnsZero()
    {
        const string rawToken = "replayed-magic-link-token";
        var tokenHash = HashToken(rawToken);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "plain-admin",
            Email = "plain-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });
        _adminRepository
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(0); // already consumed by a concurrent request

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken, null, "TestDevice", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidToken);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _twoFactorTickets
            .DidNotReceiveWithAnyArgs()
            .IssueAsync(default, default!, default, default);
    }

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 1)]
    public async Task Handle_ShouldIssueTokens_AndHonorStaySignedIn(
        bool staySignedIn,
        int expectedDays
    )
    {
        const string rawToken = "raw-magic-link-token-2";
        var tokenHash = HashToken(rawToken);
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "plain-admin",
            Email = "plain-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = false,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });
        _adminRepository
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(1);
        _adminRepository.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        _adminSecurityService.ExtractTokenData(admin).Returns(EmptyTokenData());
        _jwtService
            .GenerateAdminToken(admin.Id, admin.Username, null, "", false)
            .Returns("access-token-xyz");
        _jwtService.GenerateRefreshToken().Returns("refresh-token-xyz");

        var before = DateTime.UtcNow;
        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(
                rawToken,
                null,
                "TestDevice",
                "127.0.0.1",
                StaySignedIn: staySignedIn
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeFalse();
        result.Value.StaySignedIn.Should().Be(staySignedIn);
        result.Value.AccessToken.Should().Be("access-token-xyz");
        result.Value.RefreshToken.Should().Be("refresh-token-xyz");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.UserId == admin.Id
                    && rt.Token == "refresh-token-xyz"
                    && rt.StaySignedIn == staySignedIn
                    && rt.ExpiresAt >= before.AddDays(expectedDays).AddMinutes(-1)
                    && rt.ExpiresAt <= DateTime.UtcNow.AddDays(expectedDays).AddMinutes(1)
                ),
                Arg.Any<CancellationToken>()
            );
        await _adminRepository
            .Received(1)
            .UpdateLastLoginAtAsync(admin.Id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationFailure_WhenTenantIdCannotBeDecrypted()
    {
        _idEncryption.TryDecrypt("bad-tenant-token").Returns((Guid?)null);

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand("raw-token", "bad-tenant-token"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _adminRepository
            .DidNotReceiveWithAnyArgs()
            .GetAllByMagicLinkTokenHashAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldSupportPlatformSelection_FromMultiWorkspacePicker()
    {
        const string rawToken = "multi-ws-token";
        var tokenHash = HashToken(rawToken);
        var tenantId = Guid.NewGuid();
        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "plat",
            Email = "multi@example.test",
            TenantId = null,
            IsActive = true,
            IsAccountActivated = true,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        var tenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "acme-user",
            Email = "multi@example.test",
            TenantId = tenantId,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme",
            },
            IsActive = true,
            IsAccountActivated = true,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };

        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(
                new List<global::Identity.Domain.Entities.User> { platformAdmin, tenantAdmin }
            );
        _idEncryption.Encrypt(tenantId).Returns("enc-acme");

        // Step 1: discovery returns picker and does NOT consume the link.
        var pickerResult = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken),
            CancellationToken.None
        );
        pickerResult.IsSuccess.Should().BeTrue();
        pickerResult.Value.RequiresWorkspaceSelection.Should().BeTrue();
        pickerResult.Value.AvailableWorkspaces.Should().HaveCount(2);
        await _adminRepository
            .DidNotReceive()
            .TryConsumeMagicLinkTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // Step 2: user picks Platform Administration (IsPlatformAdmin = true).
        _adminRepository
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(2);
        _adminRepository
            .GetWithRolesAsync(platformAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);
        _adminSecurityService.ExtractTokenData(platformAdmin).Returns(EmptyTokenData());
        _jwtService
            .GenerateAdminToken(platformAdmin.Id, platformAdmin.Username, null, "", false)
            .Returns("plat-access");
        _jwtService.GenerateRefreshToken().Returns("plat-refresh");

        var loginResult = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken, TenantId: null, IsPlatformAdmin: true),
            CancellationToken.None
        );
        loginResult.IsSuccess.Should().BeTrue();
        loginResult.Value.RequiresWorkspaceSelection.Should().BeFalse();
        loginResult.Value.AccessToken.Should().Be("plat-access");
    }

    [Fact]
    public async Task Handle_ReturnsPendingPaymentSubscriptionStatus_WhenTenantSubscriptionIsPendingPayment()
    {
        const string rawToken = "pending-payment-token";
        var tokenHash = HashToken(rawToken);
        var tenantId = Guid.NewGuid();
        var subscriptionProvider = Substitute.For<ISubscriptionStatusProvider>();
        subscriptionProvider
            .GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("PendingPayment", "sports-pro", null, null, 0));

        var handler = new VerifyMagicLinkLoginCommandHandler(
            _adminRepository,
            _refreshTokenRepository,
            _jwtService,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _idEncryption,
            _localizer,
            _mapper,
            _twoFactorTickets,
            subscriptionProvider
        );

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "pending-admin",
            Email = "pending@example.test",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "PEND",
                Name = "Pending Co",
                IsActive = true,
            },
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };

        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns([admin]);
        _adminRepository
            .TryConsumeMagicLinkTokenAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(1);
        _adminRepository.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService.ExtractTokenData(admin).Returns(EmptyTokenData(tenantId));
        _jwtService
            .GenerateAdminToken(admin.Id, admin.Username, tenantId, "", false)
            .Returns("pending-access");
        _jwtService.GenerateRefreshToken().Returns("pending-refresh");

        var result = await handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SubscriptionStatus.Should().Be("PendingPayment");
        result.Value.EditionName.Should().Be("sports-pro");
        result.Value.DefaultRedirectPath.Should().Be("/");
    }
}
