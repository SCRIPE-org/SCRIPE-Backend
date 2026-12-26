using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class ForceChangePasswordCommandHandlerTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IUserSecurityService _adminSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly ForceChangePasswordCommandHandler _handler;

    public ForceChangePasswordCommandHandlerTests()
    {
        _localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => (string)ci[0]);
        _localizer[Arg.Any<string>()].Returns(ci => (string)ci[0]);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result>>>()(call.Arg<CancellationToken>())
            );
        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _handler = new ForceChangePasswordCommandHandler(
            _currentUser,
            _adminRepository,
            _refreshTokenRepository,
            _passwordHasher,
            _passwordValidator,
            _adminSecurityService,
            _permissionCache,
            _jwtService,
            _subscriptionStatusProvider,
            _unitOfWork,
            _auditService,
            _mapper,
            _localizer,
            Substitute.For<ILogger<ForceChangePasswordCommandHandler>>()
        );
    }

    private static global::Identity.Domain.Entities.User CreateAdmin(
        Guid id,
        bool mustChangePassword,
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = id,
            Username = "firstlogin.admin",
            Email = "firstlogin@scripe.test",
            FirstName = "First",
            LastName = "Login",
            PasswordHash = "old-hash",
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = mustChangePassword,
            TenantId = tenantId,
            UserRoles = [],
        };

    private void SetupTokenIssuance(global::Identity.Domain.Entities.User admin)
    {
        var tokenData = new TokenGenerationModel(
            Roles: ["SuperAdmin"],
            Permissions: ["identity.admins.read"],
            TenantId: admin.TenantId,
            HierarchyPath: "/",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService
            .ExtractTokenData(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(tokenData);
        _jwtService
            .GenerateAdminToken(
                admin.Id,
                admin.Username,
                admin.TenantId,
                "/",
                false,
                null,
                Arg.Any<bool>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<int?>()
            )
            .Returns("rotated-access-jwt");
        _jwtService.GenerateRefreshToken().Returns("rotated-refresh-token");
        _mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(call =>
            {
                var mapped = call.Arg<global::Identity.Domain.Entities.User>();
                return new UserResponse(
                    Id: "enc-admin-id",
                    Username: mapped.Username,
                    FirstName: mapped.FirstName,
                    LastName: mapped.LastName,
                    PhoneNumber: null,
                    Email: mapped.Email,
                    ProfileImageUrl: null,
                    IsActive: mapped.IsActive,
                    LastLoginAt: mapped.LastLoginAt,
                    CreatedAt: DateTime.UtcNow,
                    ModifiedAt: null,
                    Notes: null,
                    Roles: Array.Empty<UserRoleResponse>(),
                    Permissions: Array.Empty<string>(),
                    TenantId: mapped.TenantId?.ToString(),
                    TenantName: null,
                    IsSuperAdmin: false,
                    IsProtected: false,
                    IsAccountActivated: mapped.IsAccountActivated,
                    MustChangePassword: mapped.MustChangePassword
                );
            });
    }

    [Fact]
    public async Task Handle_ShouldClearMustChangePassword_RotateSessionInTransaction_AndReturnCleanTokens()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, mustChangePassword: true, tenantId: tenantId);
        var adminWithRoles = CreateAdmin(adminId, mustChangePassword: true, tenantId: tenantId);

        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(adminWithRoles);
        _passwordHasher.Verify("StrongNew#2026", "old-hash").Returns(false);
        _passwordHasher.Hash("StrongNew#2026").Returns("new-argon2-hash");

        var existingRefresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = adminId,
            Token = "old-hashed-token",
            ExpiresAt = DateTime.UtcNow.AddDays(3),
            StaySignedIn = true,
            DeviceInfo = "Chrome",
            IpAddress = "10.0.0.1",
        };
        _refreshTokenRepository
            .GetByTokenAsync("old-refresh-token", Arg.Any<CancellationToken>())
            .Returns(existingRefresh);
        _refreshTokenRepository
            .TryRevokeAsync(
                existingRefresh.Id,
                Arg.Any<string>(),
                "rotated-refresh-token",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        SetupTokenIssuance(admin);

        var result = await _handler.Handle(
            new ForceChangePasswordCommand(
                "StrongNew#2026",
                "StrongNew#2026",
                RefreshToken: "old-refresh-token"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("rotated-access-jwt");
        result.Value.RefreshToken.Should().Be("rotated-refresh-token");
        result.Value.MustChangePassword.Should().BeFalse();
        result.Value.StaySignedIn.Should().BeTrue();
        result.Value.UserProfile.Should().NotBeNull();
        result.Value.UserProfile!.MustChangePassword.Should().BeFalse();

        admin.PasswordHash.Should().Be("new-argon2-hash");
        admin.MustChangePassword.Should().BeFalse();
        admin.PasswordLastChanged.Should().NotBeNull();

        await _refreshTokenRepository
            .Received(1)
            .TryRevokeAsync(
                existingRefresh.Id,
                Arg.Any<string>(),
                "rotated-refresh-token",
                Arg.Any<CancellationToken>()
            );
        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForAdminAsync(adminId, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.UserId == adminId && rt.Token == "rotated-refresh-token"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _auditService
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.PasswordChanged,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WithoutRefreshTokenCookie_StillRotatesInActiveBearerSession()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, mustChangePassword: true);
        var adminWithRoles = CreateAdmin(adminId, mustChangePassword: true);

        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(adminWithRoles);
        _passwordHasher.Verify("StrongNew#2026", "old-hash").Returns(false);
        _passwordHasher.Hash("StrongNew#2026").Returns("new-hash");
        SetupTokenIssuance(admin);

        var result = await _handler.Handle(
            new ForceChangePasswordCommand("StrongNew#2026", "StrongNew#2026", RefreshToken: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MustChangePassword.Should().BeFalse();
        result.Value.AccessToken.Should().Be("rotated-access-jwt");
        result.Value.RefreshToken.Should().Be("rotated-refresh-token");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.UserId == adminId && rt.Token == "rotated-refresh-token"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WhenMustChangePasswordIsFalse_ShouldReturn403Forbidden()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, mustChangePassword: false);

        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(
            new ForceChangePasswordCommand("StrongNew#2026", "StrongNew#2026"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Identity.MustChangePasswordNotRequired");
    }

    [Fact]
    public async Task Handle_WhenNewPasswordReusesCurrentPassword_ShouldReturn422Validation()
    {
        var adminId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, mustChangePassword: true);

        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordHasher.Verify("SameOld#2026", "old-hash").Returns(true);

        var result = await _handler.Handle(
            new ForceChangePasswordCommand("SameOld#2026", "SameOld#2026"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTenantPasswordPolicyFails_ShouldReturnPolicyValidationError()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(adminId, mustChangePassword: true, tenantId: tenantId);
        var adminWithRoles = CreateAdmin(adminId, mustChangePassword: true, tenantId: tenantId);

        _currentUser.Id.Returns(adminId);
        _adminRepository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(adminWithRoles);
        _passwordHasher.Verify("weak", "old-hash").Returns(false);
        _passwordValidator
            .ValidateAsync("weak", tenantId, Arg.Any<CancellationToken>())
            .Returns(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Password does not meet tenant policy."
                )
            );

        var result = await _handler.Handle(
            new ForceChangePasswordCommand("weak", "weak"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        admin.MustChangePassword.Should().BeTrue();
    }

    [Fact]
    public void Validator_ShouldRejectMismatchedConfirmPassword()
    {
        var validator = new ForceChangePasswordCommandValidator();

        var validation = validator.Validate(
            new ForceChangePasswordCommand("StrongNew#2026", "Different#2026")
        );

        validation.IsValid.Should().BeFalse();
        validation
            .Errors.Should()
            .Contain(e => e.PropertyName == nameof(ForceChangePasswordCommand.ConfirmPassword));
    }
}
