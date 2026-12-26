using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Builders;
using TestCommon.Helpers;

namespace Identity.Application.Tests;

/// <summary>
/// Tests for AdminLoginCommandHandler covering all login scenarios.
/// </summary>
public class AdminLoginCommandHandlerTests
{
    // ──────────────────────────────────────────────
    // Mocks
    // ──────────────────────────────────────────────
    private readonly IUserRepository _adminRepo = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserSecurityService _adminSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly ITenantPasswordValidator _tenantPasswordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenuItemRepository =
        Substitute.For<IRoleMenuItemRepository>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILogger<UserLoginCommandHandler> _logger = Substitute.For<
        ILogger<UserLoginCommandHandler>
    >();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly IAccountSetupService _accountSetupService =
        Substitute.For<IAccountSetupService>();

    private readonly SecurityOptions _securityOptions = new()
    {
        MaxFailedAttempts = 5,
        LockoutMinutes = 15,
    };

    private readonly UserLoginCommandHandler _sut;

    public AdminLoginCommandHandlerTests()
    {
        var options = Microsoft.Extensions.Options.Options.Create(_securityOptions);

        // Default localizer behavior: return key as value
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        // Default: no workspaces (so redirect path defaults to "/")
        _workspaceRepository.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([]);
        _menuItemRepository.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([]);
        _roleMenuItemRepository
            .GetByRoleIdsAsync(Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        _sut = new UserLoginCommandHandler(
            _adminRepo,
            _refreshTokenRepo,
            _jwtService,
            _passwordHasher,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _idEncryption,
            options,
            _auditService,
            _subscriptionStatusProvider,
            _tenantPasswordValidator,
            _workspaceRepository,
            _menuItemRepository,
            _roleMenuItemRepository,
            _localizer,
            _mapper,
            _logger,
            _emailSender,
            _accountSetupService
        );
    }

    private UserLoginCommand CreateCommand(
        string username = "testadmin",
        string password = "Password@123",
        bool staySignedIn = false
    ) => new(username, password, null, "TestDevice", "127.0.0.1", false, staySignedIn);

    /// <summary>
    /// Creates a TokenGenerationModel with default values for testing.
    /// </summary>
    private static TokenGenerationModel CreateTokenData(
        List<string>? roles = null,
        List<string>? permissions = null,
        Guid? tenantId = null,
        bool isSystemProtectedAdmin = false
    ) =>
        new(
            Roles: roles ?? [],
            Permissions: permissions ?? [],
            TenantId: tenantId,
            HierarchyPath: "/",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: isSystemProtectedAdmin
        );

    /// <summary>
    /// Sets up mocks for a successful login flow.
    /// </summary>
    private void SetupSuccessfulLogin(
        global::Identity.Domain.Entities.User admin,
        TokenGenerationModel? tokenData = null
    )
    {
        _adminRepo
            .GetByIdentifierForLoginAsync(
                admin.Username,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);
        _passwordHasher.Verify(Arg.Any<string>(), admin.PasswordHash).Returns(true);
        _adminRepo.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(tokenData ?? CreateTokenData(tenantId: admin.TenantId));
        _jwtService
            .GenerateAdminToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>()
            )
            .Returns("jwt-access-token");
        _jwtService.GenerateRefreshToken().Returns("jwt-refresh-token");

        // Configure IMapper to return a stub AdminResponse for any Admin source.
        // This test is about login flow correctness, not mapping fidelity —
        // the real mapping is validated by the object-mapper tests in Core.Application.Tests.
        _mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(_ => new UserResponse(
                Id: "stub-encrypted-id",
                Username: admin.Username ?? "test",
                FirstName: admin.FirstName,
                LastName: admin.LastName,
                PhoneNumber: null,
                Email: admin.Email,
                ProfileImageUrl: null,
                IsActive: admin.IsActive,
                LastLoginAt: admin.LastLoginAt,
                CreatedAt: admin.CreatedAt,
                ModifiedAt: null,
                Notes: null,
                Roles: [],
                Permissions: [],
                TenantId: null,
                TenantName: null,
                IsSuperAdmin: admin.IsSuperAdmin,
                IsProtected: false,
                IsAccountActivated: true,
                MustChangePassword: false,
                IsTwoFactorEnabled: false
            ));
    }

    // ──────────────────────────────────────────────
    // User not found
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_UserNotFound_ReturnsUnauthorized()
    {
        _adminRepo
            .GetByIdentifierForLoginAsync("unknown", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        var result = await _sut.Handle(CreateCommand("unknown"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.InvalidCredentials);
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Handle_UserNotFound_AuditsFailedLoginAttempt()
    {
        _adminRepo
            .GetByIdentifierForLoginAsync("unknown", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        await _sut.Handle(CreateCommand("unknown"), CancellationToken.None);

        await _auditService
            .Received(1)
            .LogLoginAttemptAsync(
                "unknown",
                false,
                true,
                "Platform admin not found by username — use email or log in via tenant domain",
                Arg.Any<CancellationToken>()
            );
    }

    // ──────────────────────────────────────────────
    // Deactivated account
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_DeactivatedAccount_ReturnsUnauthorized()
    {
        var admin = new AdminBuilder().WithUsername("blocked").Blocked().Build();
        _adminRepo
            .GetByIdentifierForLoginAsync("blocked", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(admin);

        var result = await _sut.Handle(CreateCommand("blocked"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.AccountDeactivated);
    }

    // ──────────────────────────────────────────────
    // Locked out account
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_LockedOutAccount_ReturnsUnauthorized()
    {
        var admin = new AdminBuilder()
            .WithUsername("locked")
            .LockedOut(DateTime.UtcNow.AddMinutes(10))
            .Build();
        _adminRepo
            .GetByIdentifierForLoginAsync("locked", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(admin);

        var result = await _sut.Handle(CreateCommand("locked"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.AccountLocked);
    }

    [Fact]
    public async Task Handle_ExpiredLockout_ProceedsWithPasswordCheck()
    {
        var admin = new AdminBuilder()
            .WithUsername("expired-lock")
            .LockedOut(DateTime.UtcNow.AddMinutes(-1)) // Lockout expired
            .Build();
        _adminRepo
            .GetByIdentifierForLoginAsync(
                "expired-lock",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);
        _passwordHasher.Verify("Password@123", admin.PasswordHash).Returns(false);

        var result = await _sut.Handle(CreateCommand("expired-lock"), CancellationToken.None);

        // Should proceed past lockout check and fail on password
        result.ShouldBeFailure(ErrorCodes.InvalidCredentials);
    }

    // ──────────────────────────────────────────────
    // Invalid password
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_InvalidPassword_ReturnsUnauthorized()
    {
        var admin = new AdminBuilder().WithUsername("admin1").Build();
        _adminRepo
            .GetByIdentifierForLoginAsync("admin1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(admin);
        _passwordHasher.Verify("wrong", admin.PasswordHash).Returns(false);

        var result = await _sut.Handle(CreateCommand("admin1", "wrong"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_InvalidPassword_IncrementsFailedAttempts()
    {
        var admin = new AdminBuilder().WithUsername("admin1").WithFailedAttempts(0).Build();
        _adminRepo
            .GetByIdentifierForLoginAsync("admin1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(admin);
        _passwordHasher.Verify("wrong", admin.PasswordHash).Returns(false);

        await _sut.Handle(CreateCommand("admin1", "wrong"), CancellationToken.None);

        admin.FailedLoginAttempts.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MaxFailedAttempts_LocksAccount()
    {
        var admin = new AdminBuilder()
            .WithUsername("admin1")
            .WithFailedAttempts(_securityOptions.MaxFailedAttempts - 1)
            .Build();
        _adminRepo
            .GetByIdentifierForLoginAsync("admin1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(admin);
        _passwordHasher.Verify("wrong", admin.PasswordHash).Returns(false);

        await _sut.Handle(CreateCommand("admin1", "wrong"), CancellationToken.None);

        admin.LockoutEnd.Should().NotBeNull();
        admin.LockoutEnd.Should().BeAfter(DateTime.UtcNow);
    }

    // ──────────────────────────────────────────────
    // 2FA required
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_TwoFactorEnabled_ReturnsChallengeResponse()
    {
        var admin = new AdminBuilder().WithUsername("admin2fa").With2FA().Build();
        _adminRepo
            .GetByIdentifierForLoginAsync(
                "admin2fa",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);
        _passwordHasher.Verify("Password@123", admin.PasswordHash).Returns(true);

        var result = await _sut.Handle(CreateCommand("admin2fa"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.AccessToken.Should().BeEmpty();
    }

    // ──────────────────────────────────────────────
    // Successful login
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsTokens()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        SetupSuccessfulLogin(admin);

        var result = await _sut.Handle(CreateCommand("goodadmin"), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.AccessToken.Should().Be("jwt-access-token");
        result.Value.RefreshToken.Should().Be("jwt-refresh-token");
        result.Value.Requires2FA.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ValidCredentials_ResetsFailedAttempts()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").WithFailedAttempts(3).Build();
        SetupSuccessfulLogin(admin);

        await _sut.Handle(CreateCommand("goodadmin"), CancellationToken.None);

        admin.FailedLoginAttempts.Should().Be(0);
        admin.LastLoginAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Handle_ValidCredentials_StoresRefreshToken()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        SetupSuccessfulLogin(admin);

        await _sut.Handle(CreateCommand("goodadmin"), CancellationToken.None);

        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.Token == "jwt-refresh-token" && rt.UserId == admin.Id
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ValidCredentials_WithOversizedDeviceInfo_StillIssuesSession()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        SetupSuccessfulLogin(admin);
        var command = CreateCommand("goodadmin") with { DeviceInfo = new string('x', 501) };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt => rt.UserId == admin.Id && rt.DeviceInfo == null),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ValidCredentials_PrimesPermissionCache()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        var tokenData = CreateTokenData(
            roles: ["Admin"],
            permissions: ["users.view"],
            tenantId: admin.TenantId
        );
        SetupSuccessfulLogin(admin, tokenData);

        await _sut.Handle(CreateCommand("goodadmin"), CancellationToken.None);

        _permissionCache
            .Received(1)
            .PrimeCache(
                admin.Id,
                Arg.Is<IReadOnlyList<string>>(r => r.Contains("Admin")),
                Arg.Is<IReadOnlyList<string>>(p => p.Contains("users.view")),
                Arg.Any<IReadOnlyDictionary<string, List<string>>?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<bool>()
            );
    }

    [Fact]
    public async Task Handle_StaySignedInTrue_Sets7DaysExpiration()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        SetupSuccessfulLogin(admin);
        var command = CreateCommand("goodadmin", "Password@123", true);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.StaySignedIn.Should().BeTrue();
        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.StaySignedIn
                    && rt.ExpiresAt > DateTime.UtcNow.AddDays(6).AddHours(23)
                    && rt.ExpiresAt < DateTime.UtcNow.AddDays(7).AddHours(1)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_StaySignedInFalse_Sets24HoursExpiration()
    {
        var admin = new AdminBuilder().WithUsername("goodadmin").Build();
        SetupSuccessfulLogin(admin);
        var command = CreateCommand("goodadmin", "Password@123", false);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.StaySignedIn.Should().BeFalse();
        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    !rt.StaySignedIn
                    && rt.ExpiresAt > DateTime.UtcNow.AddHours(23)
                    && rt.ExpiresAt < DateTime.UtcNow.AddHours(25)
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
