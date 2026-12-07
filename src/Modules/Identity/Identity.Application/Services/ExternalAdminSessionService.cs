using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Default <see cref="IExternalAdminSessionService"/> (registered by the Identity infrastructure composition root).
/// </summary>
public sealed class ExternalAdminSessionService : IExternalAdminSessionService
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalAdminSessionService"/>.
    /// </summary>
    public ExternalAdminSessionService(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ITwoFactorPendingTicketService pendingTickets,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _pendingTickets = pendingTickets;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
    }

    /// <inheritdoc />
    public async Task<Result<ExternalAdminLoginOutcome>> CompleteLoginAsync(
        Guid adminId,
        string source,
        bool trustIdpMfa,
        bool mfaSatisfied,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct = default
    )
    {
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null || admin.IsDeleted || !admin.IsActive || !admin.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (admin.Tenant is { IsActive: false } or { IsDeleted: true })
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (admin.Tenant is { IsSuspended: true })
        {
            var locKey =
                admin.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    PreloadedAdminWithRoles: admin,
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
                return Result.Failure<ExternalAdminLoginOutcome>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            if (!tokens.Requires2FA)
            {
                await TryLogExternalSuccessAsync(admin.Username, source);
            }

            return new ExternalAdminLoginOutcome(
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

        if (HybridMfaPolicy.RequiresSecondFactor(admin, trustIdpMfa, mfaSatisfied))
        {
            var pending = await _pendingTickets.IssueAsync(admin.Id, source, staySignedIn, ct);
            return new ExternalAdminLoginOutcome(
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

        var tokenData = _adminSecurityService.ExtractTokenData(admin);
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var now = DateTime.UtcNow;
        var refreshExpiry = staySignedIn ? now.AddDays(7) : now.AddHours(24);
        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                TenantId = admin.TenantId,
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

        // Set-based stamp: Update(admin) would attach the synthetic Guid.Empty AdminRole graph.
        await _adminRepository.UpdateLastLoginAtAsync(admin.Id, now, ct);
        await TryLogExternalSuccessAsync(admin.Username, source);

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        return new ExternalAdminLoginOutcome(
            Requires2FA: false,
            TwoFactorPendingToken: null,
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            MustChangePassword: admin.MustChangePassword,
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
