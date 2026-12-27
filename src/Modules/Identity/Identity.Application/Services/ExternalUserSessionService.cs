using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Default <see cref="IExternalUserSessionService"/> (registered by the Identity infrastructure composition root).
/// </summary>
public sealed class ExternalUserSessionService : IExternalUserSessionService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalUserSessionService"/>.
    /// </summary>
    public ExternalUserSessionService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ITwoFactorPendingTicketService pendingTickets,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _pendingTickets = pendingTickets;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
    }

    /// <inheritdoc />
    public async Task<Result<ExternalUserLoginOutcome>> CompleteLoginAsync(
        Guid userId,
        string source,
        bool trustIdpMfa,
        bool mfaSatisfied,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct = default
    )
    {
        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (user.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (user.Tenant is { IsSuspended: true })
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
                    PreloadedUserWithRoles: user,
                    StaySignedIn: staySignedIn,
                    IpAddress: ipAddress,
                    EnforceMfaChallenge: true,
                    TrustIdpMfa: trustIdpMfa,
                    MfaSatisfied: mfaSatisfied,
                    TwoFactorSource: source,
                    CheckPasswordExpiry: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<ExternalUserLoginOutcome>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            if (!tokens.Requires2FA)
            {
                await TryLogExternalSuccessAsync(user.Username, source);
            }

            return new ExternalUserLoginOutcome(
                Requires2FA: tokens.Requires2FA,
                TwoFactorPendingToken: tokens.TwoFactorPendingToken,
                AccessToken: tokens.AccessToken ?? string.Empty,
                RefreshToken: tokens.RefreshToken ?? string.Empty,
                ExpiresAt: tokens.Requires2FA ? DateTime.MinValue : tokens.ExpiresAt,
                MustChangePassword: tokens.MustChangePassword,
                StaySignedIn: tokens.StaySignedIn,
                SubscriptionStatus: tokens.SubscriptionStatus,
                GracePhase: tokens.GracePhase,
                EditionName: tokens.EditionName,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment
            );
        }

        if (HybridMfaPolicy.RequiresSecondFactor(user, trustIdpMfa, mfaSatisfied))
        {
            var pending = await _pendingTickets.IssueAsync(user.Id, source, staySignedIn, ct);
            return new ExternalUserLoginOutcome(
                Requires2FA: true,
                TwoFactorPendingToken: pending,
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                ExpiresAt: DateTime.MinValue,
                MustChangePassword: false,
                StaySignedIn: staySignedIn,
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null
            );
        }

        var tokenData = _userSecurityService.ExtractTokenData(user);
        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            user.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var now = DateTime.UtcNow;
        var refreshExpiry = staySignedIn ? now.AddDays(7) : now.AddHours(24);
        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TenantId = user.TenantId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = refreshExpiry,
                AbsoluteExpiresAt = refreshExpiry,
                StaySignedIn = staySignedIn,
                IpAddress = ipAddress,
            },
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        // Set-based stamp: Update(user) would attach the synthetic Guid.Empty UserRole graph.
        await _userRepository.UpdateLastLoginAtAsync(user.Id, now, ct);
        await TryLogExternalSuccessAsync(user.Username, source);

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (user.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                user.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        return new ExternalUserLoginOutcome(
            Requires2FA: false,
            TwoFactorPendingToken: null,
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            MustChangePassword: user.MustChangePassword,
            StaySignedIn: staySignedIn,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }

    private async Task TryLogExternalSuccessAsync(string identifier, string source)
    {
        if (_auditService is null)
        {
            return;
        }

        try
        {
            await _auditService.LogLoginAttemptAsync(
                identifier,
                true,
                true,
                $"External SSO ({source})",
                CancellationToken.None
            );
        }
        catch
        {
            // Non-fatal telemetry: login succeeds even if audit logging degrades.
        }
    }
}
