using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for ExternalLoginCommand.
/// </summary>
public sealed class ExternalLoginCommandHandler
    : IRequestHandler<ExternalLoginCommand, Result<TokenResponse>>
{
    private readonly IExternalAuthService _externalAuthService;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalLoginCommandHandler"/> class.
    /// </summary>
    public ExternalLoginCommandHandler(
        IExternalAuthService externalAuthService,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _externalAuthService = externalAuthService;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Handles the external login operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ExternalLoginCommand request,
        CancellationToken ct
    )
    {
        // Validate external token
        var externalUser = await _externalAuthService.ValidateTokenAsync(
            request.Provider,
            request.Token,
            ct
        );

        if (externalUser is null)
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        if (string.IsNullOrEmpty(externalUser.Email))
        {
            return Result.Failure<TokenResponse>(
                Error.Validation(ErrorCodes.Required, _l.Required("email"))
            );
        }

        // Try to find existing user by email
        var user = await _userRepository.GetByEmailAsync(externalUser.Email, ct: ct);

        if (user is null)
        {
            // ExternalLoginCommand carries no tenant hint (no TenantCode/TenantId field) — unlike
            // RegisterUserCommandHandler, which resolves a real Tenant from a required TenantCode
            // before ever constructing a User, this handler had no way to set a real TenantId.
            // User.TenantId is a non-nullable Guid, so the unset property silently defaulted to
            // Guid.Empty — a live, reachable account with no real tenant affiliation. Rather than
            // create a mistenanted "ghost" user, decline and route the caller through normal
            // registration (same signal shape as the SAML/OIDC "no linked account" case).
            // See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-10.
            return Result.Failure<TokenResponse>(
                Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
            );
        }
        else
        {
            // ── Security gates: same checks as all other token-issuing paths ──
            // Check tenant suspension FIRST — show the real reason instead of generic deactivated
            if (user.Tenant != null && user.Tenant.IsSuspended)
            {
                var isCanceled = user.Tenant.SuspensionType == "Canceled";
                var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
                );
            }

            if (!user.IsActive)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            // Add provider to existing user if not already present
            var currentProviders = (AuthProvider)user.Providers;
            if (!currentProviders.HasFlag(externalUser.Provider))
            {
                user.Providers = (int)(currentProviders | externalUser.Provider);
            }

            // Update email verified status if provider confirms it
            if (externalUser.EmailVerified && !user.IsEmailVerified)
            {
                user.IsEmailVerified = true;
            }

            user.LastLoginAt = DateTime.UtcNow;
        }

        // Generate tokens
        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        // Store refresh token
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = refreshTokenValue,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            CreatedAt = DateTime.UtcNow,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
