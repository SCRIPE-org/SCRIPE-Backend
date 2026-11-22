using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.User;

/// <summary>
/// Executes the business operations for processing the <see cref="UserLoginCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UserLoginCommandHandler
    : IRequestHandler<UserLoginCommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly SecurityOptions _securityOptions;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserLoginCommandHandler"/> class.
    /// </summary>
    public UserLoginCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IOptions<SecurityOptions> securityOptions,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _securityOptions = securityOptions.Value;
        _l = localizer;
    }

    /// <summary>
    /// Handles the user login operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(UserLoginCommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByUsernameOrEmailAsync(request.Username, ct);
        if (user == null)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Check if locked out
        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                _l[
                    "auth.accountLocked",
                    new { minutes = (int)(user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes }
                ]
            );
        }

        // Check tenant deactivation, soft-delete, and suspension FIRST (before IsActive)
        if (user.Tenant != null && (!user.Tenant.IsActive || user.Tenant.IsDeleted))
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        // Suspension deactivates users, so show the real reason
        if (user.Tenant != null && user.Tenant.IsSuspended)
        {
            var isCanceled = user.Tenant.SuspensionType == "Canceled";
            var reason = user.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        if (!user.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!user.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // Verify password
        if (!user.VerifyPassword(request.Password, _passwordHasher.Verify))
        {
            // Record failed attempt
            user.RecordFailedAttempt(
                _securityOptions.MaxFailedAttempts,
                _securityOptions.LockoutMinutes
            );
            await _unitOfWork.SaveChangesAsync(ct);

            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // 2FA Challenge
        if (user.IsTwoFactorEnabled)
        {
            // Return response indicating 2FA is required, without tokens
            return new TokenResponse(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                ExpiresAt: DateTime.UtcNow,
                Requires2FA: true
            );
        }

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.StaySignedIn
                ? DateTime.UtcNow.AddDays(7)
                : DateTime.UtcNow.AddHours(24),
            StaySignedIn = request.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Reset failed attempts on successful login
        user.LastLoginAt = DateTime.UtcNow;
        user.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            StaySignedIn: request.StaySignedIn
        );
    }
}
