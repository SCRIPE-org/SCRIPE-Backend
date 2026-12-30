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
/// Tests for UserLoginCommandHandler covering all login scenarios.
/// </summary>
public class UserLoginCommandHandlerTests
{
    // ──────────────────────────────────────────────
    // Mocks
    // ──────────────────────────────────────────────
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepo =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserSecurityService _userSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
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

    public UserLoginCommandHandlerTests()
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
            _userRepo,
            _refreshTokenRepo,
            _jwtService,
            _passwordHasher,
            _unitOfWork,
            _userSecurityService,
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
        string username = "testuser",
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
        bool isSystemProtectedUser = false
    ) =>
        new(
            Roles: roles ?? [],
            Permissions: permissions ?? [],
            TenantId: tenantId,
            HierarchyPath: "/",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedUser: isSystemProtectedUser
        );

    /// <summary>
    /// Sets up mocks for a successful login flow.
    /// </summary>
    private void SetupSuccessfulLogin(
        global::Identity.Domain.Entities.User user,
        TokenGenerationModel? tokenData = null
    )
    {
        _userRepo
            .GetByIdentifierForLoginAsync(
                user.Username,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), user.PasswordHash).Returns(true);
        _userRepo.GetWithRolesAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(tokenData ?? CreateTokenData(tenantId: user.TenantId));
        _jwtService
            .GenerateUserToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>()
            )
            .Returns("jwt-access-token");
        _jwtService.GenerateRefreshToken().Returns("jwt-refresh-token");

        // Configure IMapper to return a stub UserResponse for any User source.
        // This test is about login flow correctness, not mapping fidelity —
        // the real mapping is validated by the object-mapper tests in Core.Application.Tests.
        _mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(_ => new UserResponse(
                Id: "stub-encrypted-id",
                Username: user.Username ?? "test",
                FirstName: user.FirstName,
                LastName: user.LastName,
                PhoneNumber: null,
                Email: user.Email,
                ProfileImageUrl: null,
                IsActive: user.IsActive,
                LastLoginAt: user.LastLoginAt,
                CreatedAt: user.CreatedAt,
                ModifiedAt: null,
                Notes: null,
                Roles: [],
                Permissions: [],
                TenantId: null,
                TenantName: null,
                IsSuperUser: user.IsSuperUser,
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
        _userRepo
            .GetByIdentifierForLoginAsync("unknown", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        var result = await _sut.Handle(CreateCommand("unknown"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.InvalidCredentials);
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Handle_UserNotFound_AuditsFailedLoginAttempt()
    {
        _userRepo
            .GetByIdentifierForLoginAsync("unknown", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        await _sut.Handle(CreateCommand("unknown"), CancellationToken.None);

        await _auditService
            .Received(1)
            .LogLoginAttemptAsync(
                "unknown",
                false,
                true,
                "Platform user not found by username — use email or log in via tenant domain",
                Arg.Any<CancellationToken>()
            );
    }

    // ──────────────────────────────────────────────
    // Deactivated account
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_DeactivatedAccount_ReturnsUnauthorized()
    {
        var user = new UserBuilder().WithUsername("blocked").Blocked().Build();
        _userRepo
            .GetByIdentifierForLoginAsync("blocked", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(user);

        var result = await _sut.Handle(CreateCommand("blocked"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.AccountDeactivated);
    }

    // ──────────────────────────────────────────────
    // Locked out account
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_LockedOutAccount_ReturnsUnauthorized()
    {
        var user = new UserBuilder()
            .WithUsername("locked")
            .LockedOut(DateTime.UtcNow.AddMinutes(10))
            .Build();
        _userRepo
            .GetByIdentifierForLoginAsync("locked", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(user);

        var result = await _sut.Handle(CreateCommand("locked"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.AccountLocked);
    }

    [Fact]
    public async Task Handle_ExpiredLockout_ProceedsWithPasswordCheck()
    {
        var user = new UserBuilder()
            .WithUsername("expired-lock")
            .LockedOut(DateTime.UtcNow.AddMinutes(-1)) // Lockout expired
            .Build();
        _userRepo
            .GetByIdentifierForLoginAsync(
                "expired-lock",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);
        _passwordHasher.Verify("Password@123", user.PasswordHash).Returns(false);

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
        var user = new UserBuilder().WithUsername("user1").Build();
        _userRepo
            .GetByIdentifierForLoginAsync("user1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _passwordHasher.Verify("wrong", user.PasswordHash).Returns(false);

        var result = await _sut.Handle(CreateCommand("user1", "wrong"), CancellationToken.None);

        result.ShouldBeFailure(ErrorCodes.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_InvalidPassword_IncrementsFailedAttempts()
    {
        var user = new UserBuilder().WithUsername("user1").WithFailedAttempts(0).Build();
        _userRepo
            .GetByIdentifierForLoginAsync("user1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _passwordHasher.Verify("wrong", user.PasswordHash).Returns(false);

        await _sut.Handle(CreateCommand("user1", "wrong"), CancellationToken.None);

        user.FailedLoginAttempts.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MaxFailedAttempts_LocksAccount()
    {
        var user = new UserBuilder()
            .WithUsername("user1")
            .WithFailedAttempts(_securityOptions.MaxFailedAttempts - 1)
            .Build();
        _userRepo
            .GetByIdentifierForLoginAsync("user1", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _passwordHasher.Verify("wrong", user.PasswordHash).Returns(false);

        await _sut.Handle(CreateCommand("user1", "wrong"), CancellationToken.None);

        user.LockoutEnd.Should().NotBeNull();
        user.LockoutEnd.Should().BeAfter(DateTime.UtcNow);
    }

    // ──────────────────────────────────────────────
    // 2FA required
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_TwoFactorEnabled_ReturnsChallengeResponse()
    {
        var user = new UserBuilder().WithUsername("user2fa").With2FA().Build();
        _userRepo
            .GetByIdentifierForLoginAsync(
                "user2fa",
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);
        _passwordHasher.Verify("Password@123", user.PasswordHash).Returns(true);

        var result = await _sut.Handle(CreateCommand("user2fa"), CancellationToken.None);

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
        var user = new UserBuilder().WithUsername("gooduser").Build();
        SetupSuccessfulLogin(user);

        var result = await _sut.Handle(CreateCommand("gooduser"), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.AccessToken.Should().Be("jwt-access-token");
        result.Value.RefreshToken.Should().Be("jwt-refresh-token");
        result.Value.Requires2FA.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ValidCredentials_ResetsFailedAttempts()
    {
        var user = new UserBuilder().WithUsername("gooduser").WithFailedAttempts(3).Build();
        SetupSuccessfulLogin(user);

        await _sut.Handle(CreateCommand("gooduser"), CancellationToken.None);

        user.FailedLoginAttempts.Should().Be(0);
        user.LastLoginAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Handle_ValidCredentials_StoresRefreshToken()
    {
        var user = new UserBuilder().WithUsername("gooduser").Build();
        SetupSuccessfulLogin(user);

        await _sut.Handle(CreateCommand("gooduser"), CancellationToken.None);

        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.Token == "jwt-refresh-token" && rt.UserId == user.Id
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ValidCredentials_WithOversizedDeviceInfo_StillIssuesSession()
    {
        var user = new UserBuilder().WithUsername("gooduser").Build();
        SetupSuccessfulLogin(user);
        var command = CreateCommand("gooduser") with { DeviceInfo = new string('x', 501) };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _refreshTokenRepo
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt => rt.UserId == user.Id && rt.DeviceInfo == null),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ValidCredentials_PrimesPermissionCache()
    {
        var user = new UserBuilder().WithUsername("gooduser").Build();
        var tokenData = CreateTokenData(
            roles: ["User"],
            permissions: ["users.view"],
            tenantId: user.TenantId
        );
        SetupSuccessfulLogin(user, tokenData);

        await _sut.Handle(CreateCommand("gooduser"), CancellationToken.None);

        _permissionCache
            .Received(1)
            .PrimeCache(
                user.Id,
                Arg.Is<IReadOnlyList<string>>(r => r.Contains("User")),
                Arg.Is<IReadOnlyList<string>>(p => p.Contains("users.view")),
                Arg.Any<IReadOnlyDictionary<string, List<string>>?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<bool>()
            );
    }

    [Fact]
    public async Task Handle_StaySignedInTrue_Sets7DaysExpiration()
    {
        var user = new UserBuilder().WithUsername("gooduser").Build();
        SetupSuccessfulLogin(user);
        var command = CreateCommand("gooduser", "Password@123", true);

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
        var user = new UserBuilder().WithUsername("gooduser").Build();
        SetupSuccessfulLogin(user);
        var command = CreateCommand("gooduser", "Password@123", false);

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
