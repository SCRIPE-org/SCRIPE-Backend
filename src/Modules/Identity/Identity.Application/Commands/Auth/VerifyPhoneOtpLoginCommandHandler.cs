using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for VerifyPhoneOtpLoginCommand.
/// Verifies the 6-digit phone OTP and issues JWT tokens on success.
///
/// Multi-workspace flow (when TenantId is null):
///   1. Find all admin accounts matching the identifier across ALL tenants.
///   2. Verify OTP against any/all of them (OTP is keyed by email so all share it).
///   3. If a single active admin is found → issue JWT directly.
///   4. If multiple active admins → return workspace selection response.
///
/// Single-workspace flow (when TenantId is provided):
///   → Direct lookup by identifier + tenantId, same as before.
///
/// Performs all standard login checks (active, activated, lockout, tenant status).
/// Phone OTP counts as first-factor only — 2FA is still required if enabled.
/// </summary>
public sealed partial class VerifyPhoneOtpLoginCommandHandler
    : IRequestHandler<VerifyPhoneOtpLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IOtpService _otpService;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IAuditService _auditService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ILogger<VerifyPhoneOtpLoginCommandHandler> _logger;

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
        ILogger<VerifyPhoneOtpLoginCommandHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _otpService = otpService;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _auditService = auditService;
        _mapper = mapper;
        _l = localizer;
        _logger = logger;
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

        // ── CASE A: Tenant-scoped login (TenantId provided) ──────────────────────
        // User already selected a workspace — direct lookup, same as before.
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            Guid? tenantId = null;
            if (Guid.TryParse(request.TenantId, out var parsed))
                tenantId = parsed;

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
        var activeAdmins = allAdmins.Where(a => a.IsActive && a.IsAccountActivated).ToList();

        if (activeAdmins.Count == 0)
        {
            // Enumeration-safe: always return generic error
            await _auditService.LogLoginAttemptAsync(
                identifier,
                false,
                true,
                "Unknown user (phone OTP multi)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // Verify OTP against the first admin's email (OTP is keyed by email,
        // and all admins for the same email share the same OTP store key).
        var firstAdmin = activeAdmins[0];
        var otpResult = await _otpService.VerifyOtpAsync(
            firstAdmin.Email,
            request.Code,
            OtpPurpose.PhoneOtpLogin,
            ct
        );

        if (!otpResult.IsValid)
        {
            _logger.LogWarning(
                "Phone OTP verification failed for identifier {Identifier} (multi-workspace). Remaining: {Remaining}",
                identifier,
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

        // ── Single workspace → issue JWT directly ────────────────────────────────
        if (activeAdmins.Count == 1)
        {
            return await IssueTokenAsync(activeAdmins[0], request, ct);
        }

        // ── Multiple workspaces → return workspace selection response ─────────────
        _logger.LogInformation(
            "Phone OTP verified for {Identifier}. Returning workspace picker with {Count} workspaces.",
            identifier,
            activeAdmins.Count
        );

        var workspaces = activeAdmins
            .Select(a => new WorkspaceChoiceDto(
                TenantId: a.TenantId.HasValue ? a.TenantId.Value.ToString() : "",
                TenantCode: a.Tenant?.Code ?? "",
                TenantName: a.Tenant?.Name
                    ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                LogoUrl: a.Tenant?.Settings?.LogoUrl,
                IsPlatformAdmin: a.TenantId == null,
                IsActivated: a.IsAccountActivated,
                IsDisabled: !a.IsActive,
                DisabledReason: null,
                IsPasswordVerified: true, // phone OTP = credentials verified
                IsLocked: false,
                LockedUntil: null
            ))
            .ToList();

        return Result<TokenResponse>.Success(
            new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                RequiresWorkspaceSelection: true,
                AvailableWorkspaces: workspaces,
                DefaultRedirectPath: "/hub"
            )
        );
    }
}
