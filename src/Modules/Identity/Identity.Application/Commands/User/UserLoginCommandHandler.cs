using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.User;

public sealed class UserLoginCommandHandler : ICommandHandler<UserLoginCommand, TokenResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly SecurityOptions _securityOptions;
    private readonly ILocalizer _l;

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

        // Check tenant suspension FIRST (before IsActive)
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

        // Verify password
        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            // Record failed attempt
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= _securityOptions.MaxFailedAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(_securityOptions.LockoutMinutes);
            }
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
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // Reset failed attempts on successful login
        user.LastLoginAt = DateTime.UtcNow;
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
