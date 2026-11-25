using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for VerifyPhoneOtpLoginCommand.
/// Verifies the 6-digit phone OTP and issues JWT tokens on success.
///
/// Workspace resolution:
///   - <c>TenantId</c> provided (encrypted id, <see cref="IIdEncryptionService.TryDecrypt"/>): direct
///     lookup of that workspace's admin. A non-empty value that cannot be decrypted is rejected
///     (422) — never widened to platform scope. An encrypted <see cref="Guid.Empty"/> / empty value
///     means "platform".
///   - <c>TenantId</c> empty: multi-workspace discovery across ALL tenants. The workspaces must
///     belong to ONE person (same e-mail — the OTP is keyed by e-mail); an identifier that matches
///     different people (e.g. the same username in two tenants) is refused and the caller must
///     supply the tenant. With one workspace the session is issued directly; with several the OTP
///     is only PEEKED (not consumed) and a workspace picker is returned — the picked workspace is
///     then verified with <c>TenantId</c> set, which consumes the OTP.
///
/// Security invariants:
///   - OTP is single-use and attempt-capped by <see cref="IOtpService"/> (atomic increment/consume).
///   - Account-health gates identical to password login: active, activated, tenant active and not
///     suspended, and <c>LockoutEnd</c> (<c>AUTH_ACCOUNT_LOCKED</c>).
///   - 2FA: phone OTP is a first factor only — admins that must pass a second factor get
///     <c>Requires2FA</c> + <c>TwoFactorPendingToken</c> (source <c>"phone-otp"</c>) instead of tokens.
///   - Token issuance is shared with magic link through <see cref="PasswordlessSessionIssuer"/>.
/// </summary>
public sealed partial class VerifyPhoneOtpLoginCommandHandler
    : IRequestHandler<VerifyPhoneOtpLoginCommand, Result<TokenResponse>>
{
    /// <summary>Source tag stored in the 2FA pending ticket for phone-OTP logins.</summary>
    public const string TwoFactorSource = "phone-otp";

    private readonly IAdminRepository _adminRepository;
    private readonly IOtpService _otpService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ILogger<VerifyPhoneOtpLoginCommandHandler> _logger;
    private readonly PasswordlessSessionIssuer _sessionIssuer;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPhoneOtpLoginCommandHandler"/> class.
    /// </summary>
    public VerifyPhoneOtpLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IOtpService otpService,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IAuditService auditService,
        IMapper mapper,
        ILocalizer localizer,
        ILogger<VerifyPhoneOtpLoginCommandHandler> logger,
        IIdEncryptionService idEncryption,
        ITwoFactorPendingTicketService twoFactorTickets,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _adminRepository = adminRepository;
        _otpService = otpService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _auditService = auditService;
        _idEncryption = idEncryption;
        _l = localizer;
        _logger = logger;
        _sessionIssuer = new PasswordlessSessionIssuer(
            adminRepository,
            refreshTokenRepository,
            jwtService,
            unitOfWork,
            adminSecurityService,
            permissionCache,
            mapper,
            twoFactorTickets,
            localizer,
            subscriptionStatusProvider,
            sessionIssuerService
        );
    }

    /// <summary>
    /// Verifies a phone OTP login request for either an explicit workspace or cross-tenant discovery.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyPhoneOtpLoginCommand request,
        CancellationToken ct
    )
    {
        var identifier = request.Identifier.Trim();

        // ── CASE A: Tenant-scoped (or explicit platform) login ───────────────────
        // User already selected a workspace — direct lookup.
        if (!string.IsNullOrWhiteSpace(request.TenantId) || request.IsPlatformAdmin)
        {
            Guid? tenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TenantId))
            {
                var decrypted = _idEncryption.TryDecrypt(request.TenantId);
                if (decrypted is null)
                    return Error.Validation(ErrorCodes.InvalidId, _l["auth.invalidTenantId"]);

                tenantId = decrypted == Guid.Empty ? null : decrypted;
            }

            var admin = await _adminRepository.GetByIdentifierForLoginAsync(
                identifier,
                tenantId,
                ct
            );
            if (admin is null)
            {
                await _auditService.LogLoginAttemptAsync(
                    identifier,
                    false,
                    true,
                    "Unknown user (phone OTP)",
                    ct
                );
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            return await VerifySingleAdminAsync(admin, request, ct);
        }

        // ── CASE B: No TenantId — multi-workspace discovery ───────────────────────
        // Find all matching admins across all tenants, then verify OTP.
        var allAdmins = await _adminRepository.FindByIdentifierAcrossTenantsAsync(identifier, ct);
        var activeAdmins = allAdmins
            .Where(a => a.IsActive && a.IsAccountActivated && IsTenantUsable(a))
            .ToList();

        // Enumeration-safe: unknown identifier AND an identifier that resolves to different
        // people (different OTP mailboxes) both get the same generic error.
        if (
            activeAdmins.Count == 0
            || activeAdmins
                .Select(a => a.Email.Trim().ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .Count() > 1
        )
        {
            await _auditService.LogLoginAttemptAsync(
                identifier,
                false,
                true,
                "Unknown or ambiguous user (phone OTP multi)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Single workspace → regular verification + session issuance ───────────
        if (activeAdmins.Count == 1)
            return await VerifySingleAdminAsync(activeAdmins[0], request, ct);

        // ── Multiple workspaces → PEEK the OTP, return the workspace picker ──────
        // The OTP is not consumed here: the picked workspace is verified through CASE A,
        // which consumes it exactly once.
        var otpResult = await _otpService.PeekOtpAsync(
            activeAdmins[0].Email,
            request.Code,
            OtpPurpose.PhoneOtpLogin,
            ct
        );

        if (!otpResult.IsValid)
        {
            _logger.LogWarning(
                "Phone OTP verification failed for multi-workspace login (primary admin {AdminId}). Remaining: {Remaining}",
                activeAdmins[0].Id,
                otpResult.RemainingAttempts
            );
            await _auditService.LogLoginAttemptAsync(
                identifier,
                false,
                true,
                "Invalid phone OTP",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidOtp"]);
        }

        _logger.LogInformation(
            "Phone OTP verified for multi-workspace login (primary admin {AdminId}). Returning workspace picker with {Count} workspaces.",
            activeAdmins[0].Id,
            activeAdmins.Count
        );

        var now = DateTime.UtcNow;
        var workspaces = activeAdmins
            .Select(a =>
            {
                var isLocked = a.LockoutEnd.HasValue && a.LockoutEnd > now;
                return new WorkspaceChoiceDto(
                    TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                    TenantCode: a.Tenant?.Code ?? "",
                    TenantName: a.Tenant?.Name
                        ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                    LogoUrl: a.Tenant?.Settings?.LogoUrl,
                    IsPlatformAdmin: a.TenantId == null,
                    IsActivated: a.IsAccountActivated,
                    IsDisabled: isLocked,
                    DisabledReason: isLocked
                        ? AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, a.LockoutEnd)
                        : null,
                    IsPasswordVerified: true, // phone OTP = credentials verified
                    IsLocked: isLocked,
                    LockedUntil: isLocked ? a.LockoutEnd : null
                );
            })
            .ToList();

        return new TokenResponse(
            AccessToken: string.Empty,
            RefreshToken: string.Empty,
            ExpiresAt: DateTime.MinValue,
            StaySignedIn: request.StaySignedIn,
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces,
            DefaultRedirectPath: "/"
        );
    }

    private static bool IsTenantUsable(AdminEntity admin) =>
        admin.Tenant is null || (admin.Tenant.IsActive && !admin.Tenant.IsSuspended);
}
