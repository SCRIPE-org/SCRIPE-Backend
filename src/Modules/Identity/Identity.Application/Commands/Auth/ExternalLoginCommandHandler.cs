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
/// Handler for <see cref="ExternalLoginCommand"/> (built-in social providers: Google, Facebook, Apple, Microsoft).
/// Resolution order:
/// 1. Existing <c>ExternalLogin(ProviderName, ProviderKey)</c> binding first.
/// 2. Verified-email auto-linking only when <c>EmailVerified</c> is true, the email uniquely resolves to
///    a single tenant user, and that user is not already bound to a different subject for this provider.
/// 3. Enforces tenant suspension, account active/activated state, <c>LockoutEnd</c>, and user TOTP 2FA via
///    a user-bound <see cref="ITwoFactorPendingTicketService"/> ticket.
/// </summary>
public sealed class ExternalLoginCommandHandler
    : IRequestHandler<ExternalLoginCommand, Result<TokenResponse>>
{
    private readonly IExternalAuthService _externalAuthService;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalLoginCommandHandler"/> class.
    /// </summary>
    public ExternalLoginCommandHandler(
        IExternalAuthService externalAuthService,
        IExternalLoginRepository externalLoginRepository,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        ITwoFactorPendingTicketService pendingTickets,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _externalAuthService = externalAuthService;
        _externalLoginRepository = externalLoginRepository;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _pendingTickets = pendingTickets;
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
        var providerName = request.Provider.Trim().ToLowerInvariant();

        // 1. Cryptographically validate the external provider token
        var externalUser = await _externalAuthService.ValidateTokenAsync(
            providerName,
            request.Token,
            ct
        );

        if (externalUser is null || string.IsNullOrWhiteSpace(externalUser.ProviderId))
        {
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        // 2. Resolve by (ProviderName, ProviderKey) FIRST — never trust email before stable subject binding
        Identity.Domain.Entities.User? user;
        var shouldCreateLink = false;

        var existingLogin = await _externalLoginRepository.GetByProviderAsync(
            providerName,
            externalUser.ProviderId,
            ct
        );

        if (existingLogin is not null)
        {
            // An ExternalLogin bound to an Admin must never authenticate a User
            if (existingLogin.UserId is not { } linkedUserId)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            user = await _userRepository.GetByIdTrackedWithTenantAsync(linkedUserId, ct);
            if (user is null || user.IsDeleted)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }
        }
        else
        {
            // 3. Verified-email auto-linking ONLY when the provider explicitly proved email ownership
            if (string.IsNullOrWhiteSpace(externalUser.Email) || !externalUser.EmailVerified)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            var matchingUsers = await _userRepository.FindByEmailAcrossTenantsAsync(
                externalUser.Email,
                ct
            );

            if (matchingUsers.Count == 0)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            // Reject ambiguous cross-tenant (or duplicate) email matches — built-in social login carries no tenant hint
            if (matchingUsers.Count > 1 || matchingUsers[0].TenantId == Guid.Empty)
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(ErrorCodes.TenantInvalidContext, _l["auth.invalidTenantId"])
                );
            }

            user = matchingUsers[0];

            // Subject-swap guard: never silently re-bind a user already linked to this provider with a different subject
            var existingProviderLink = await _externalLoginRepository.GetByUserAndProviderAsync(
                user.Id,
                providerName,
                ct
            );
            if (
                existingProviderLink is not null
                && !string.Equals(
                    existingProviderLink.ProviderKey,
                    externalUser.ProviderId,
                    StringComparison.Ordinal
                )
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
                );
            }

            shouldCreateLink = existingProviderLink is null;
        }

        // 4. Security gates — enforce tenant suspension, active state, and lockout before linking or issuing tokens
        var gateFailure = ValidateAccountEligibility(user);
        if (gateFailure is not null)
        {
            return Result.Failure<TokenResponse>(gateFailure);
        }

        var now = DateTime.UtcNow;
        var hasUserMutations = false;

        if (shouldCreateLink)
        {
            var displayName = BuildDisplayName(externalUser.FirstName, externalUser.LastName);
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    ProviderName = providerName,
                    ProviderKey = externalUser.ProviderId,
                    Email = externalUser.Email,
                    DisplayName = displayName,
                    IdentityProviderId = null,
                    LinkedAt = now,
                    LastUsedAt = now,
                },
                ct
            );
            hasUserMutations = true;
        }

        // Record built-in provider flag on user profile
        var currentProviders = (AuthProvider)user.Providers;
        if (!currentProviders.HasFlag(externalUser.Provider))
        {
            user.Providers = (int)(currentProviders | externalUser.Provider);
            hasUserMutations = true;
        }

        if (externalUser.EmailVerified && !user.IsEmailVerified)
        {
            user.IsEmailVerified = true;
            hasUserMutations = true;
        }

        // 5. Enforce TOTP 2FA: issue a user-bound pending ticket and withhold session tokens until verified
        if (user.IsTwoFactorEnabled)
        {
            if (hasUserMutations)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var pendingToken = await _pendingTickets.IssueForUserAsync(
                user.Id,
                $"user:external:{providerName}",
                staySignedIn: false,
                ct
            );
            return TokenResponse.TwoFactorChallenge(pendingToken);
        }

        // 6. Issue tokens
        user.LastLoginAt = now;

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = refreshTokenValue,
            UserId = user.Id,
            ExpiresAt = now.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            CreatedAt = now,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: now.AddHours(1)
        );
    }

    private Error? ValidateAccountEligibility(Identity.Domain.Entities.User user)
    {
        if (user.Tenant is not null && user.Tenant.IsSuspended)
        {
            var isCanceled = user.Tenant.SuspensionType == "Canceled";
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (user.Tenant is not null && (!user.Tenant.IsActive || user.Tenant.IsDeleted))
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        return null;
    }

    private static string? BuildDisplayName(string? firstName, string? lastName)
    {
        var combined = string.Join(
            " ",
            new[] { firstName, lastName }.Where(part => !string.IsNullOrWhiteSpace(part))
        );
        return string.IsNullOrWhiteSpace(combined) ? null : combined;
    }
}
