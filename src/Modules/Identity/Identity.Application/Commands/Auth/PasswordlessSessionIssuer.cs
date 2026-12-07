using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared "primary factor already proven" session issuance for passwordless logins
/// (magic link, phone OTP). Keeps the 2FA gate, refresh-token lifetime policy and
/// last-login bookkeeping in ONE place so the two flows can never drift apart.
/// </summary>
/// <remarks>
/// Not DI-registered on purpose: handlers construct it from their own injected dependencies.
/// Callers MUST have already verified the primary factor, the account-health gates
/// (active / activated / tenant status / <c>LockoutEnd</c>) and consumed the single-use secret.
/// </remarks>
internal sealed class PasswordlessSessionIssuer
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IMapper _mapper;
    private readonly ITwoFactorPendingTicketService _twoFactorTickets;
    private readonly ILocalizer _l;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly ISessionIssuerService? _sessionIssuerService;

    /// <summary>Creates a new issuer bound to the calling handler's dependencies.</summary>
    public PasswordlessSessionIssuer(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IMapper mapper,
        ITwoFactorPendingTicketService twoFactorTickets,
        ILocalizer localizer,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _mapper = mapper;
        _twoFactorTickets = twoFactorTickets;
        _l = localizer;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _sessionIssuerService = sessionIssuerService;
    }

    /// <summary>
    /// Either parks the login behind a 2FA pending ticket (source tag <paramref name="twoFactorSource"/>)
    /// or mints the access + refresh token pair. Refresh lifetime mirrors password login:
    /// 7 days with <paramref name="staySignedIn"/>, 24 hours otherwise.
    /// </summary>
    /// <param name="secondFactorSatisfied">
    /// True only for flows where a second factor was already satisfied by an authenticated session (QR approval —
    /// see <c>ApproveQrSessionCommandHandler</c>); skips the 2FA gate.
    /// </param>
    /// <param name="preloadedAdminWithRoles">The admin with its role graph when the caller already loaded it (avoids a second query).</param>
    public async Task<Result<TokenResponse>> IssueAsync(
        AdminEntity admin,
        string twoFactorSource,
        bool staySignedIn,
        string? deviceInfo,
        string? ipAddress,
        CancellationToken ct,
        bool secondFactorSatisfied = false,
        AdminEntity? preloadedAdminWithRoles = null
    )
    {
        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    PreloadedAdminWithRoles: preloadedAdminWithRoles,
                    StaySignedIn: staySignedIn,
                    DeviceInfo: deviceInfo,
                    IpAddress: ipAddress,
                    EnforceMfaChallenge: !secondFactorSatisfied,
                    MfaSatisfied: secondFactorSatisfied,
                    TwoFactorSource: twoFactorSource,
                    CheckPasswordExpiry: true,
                    RecordLoginActivity: true,
                    DefaultRedirectPath: "/"
                ),
                ct
            );
            return issued.IsFailure
                ? Result.Failure<TokenResponse>(issued.Error)
                : Result.Success(issued.Value.Tokens);
        }

        // SF-2: a passwordless primary factor never replaces the SCRIPE second factor.
        if (
            !secondFactorSatisfied
            && HybridMfaPolicy.RequiresSecondFactor(admin, trustIdpMfa: false, mfaSatisfied: false)
        )
        {
            var ticket = await _twoFactorTickets.IssueAsync(
                admin.Id,
                twoFactorSource,
                staySignedIn,
                ct
            );
            return TokenResponse.TwoFactorChallenge(ticket, staySignedIn);
        }

        var adminWithRoles = preloadedAdminWithRoles
            ?? await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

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
                DeviceInfo = deviceInfo,
                IpAddress = ipAddress,
            },
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        // Set-based update: the synthetic role graph loaded above must never reach the change tracker.
        await _adminRepository.UpdateLastLoginAtAsync(admin.Id, now, ct);

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (admin.TenantId.HasValue && _subscriptionStatusProvider is not null)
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

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            StaySignedIn: staySignedIn,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile,
            DefaultRedirectPath: "/"
        );
    }
}
