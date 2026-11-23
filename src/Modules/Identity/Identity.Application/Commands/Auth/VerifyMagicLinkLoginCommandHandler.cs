using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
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
/// Verifies a magic-link login token and issues a full JWT session (or returns
/// a workspace picker when the email belongs to multiple workspaces).
///
/// Security invariants:
///   - Token compared via SHA256 hash (SHA256 is preimage-resistant).
///   - Single-use: the hash is cleared on ALL admin records by ONE atomic conditional UPDATE
///     (<see cref="IAdminRepository.TryConsumeMagicLinkTokenAsync"/>); of N concurrent redemptions
///     exactly one wins, the rest get the generic invalid-link error (anti-replay).
///   - Expired tokens rejected regardless of hash match.
///   - Token-state failures return the same generic error (enumeration-safe).
///   - All account-health checks are identical to password login — no weaker path:
///     active, activated, tenant not suspended, and <c>LockoutEnd</c> (locked ⇒ <c>AUTH_ACCOUNT_LOCKED</c>).
///     A locked account does NOT consume the link (the owner may retry once the lock expires).
///   - 2FA: admins that must pass a second factor (<see cref="HybridMfaPolicy"/>) never receive
///     tokens here; they get <c>Requires2FA</c> + a single-use 5-minute <c>TwoFactorPendingToken</c>
///     (source <c>"magic-link"</c>) redeemed via <c>Verify2FACommand</c> without a password.
///   - A malformed (undecryptable) non-empty <c>TenantId</c> is rejected (422) — it is never widened
///     to platform-wide discovery.
///
/// Multi-workspace flow:
///   1. GetAllByMagicLinkTokenHashAsync returns ALL admin records with this hash.
///   2. If 1 valid admin → issue JWT directly (existing single-workspace behaviour).
///   3. If multiple valid admins → return RequiresWorkspaceSelection + workspace list.
///      Frontend shows workspace picker; user selects one and calls
///      POST /auth/magic-link/verify again with the token + chosen (encrypted) tenantId.
///   4. The second call re-validates the token (still valid — not consumed by the picker step)
///      and issues JWT for the selected workspace only, consuming the token for all workspaces.
/// </summary>
public sealed partial class VerifyMagicLinkLoginCommandHandler
    : IRequestHandler<VerifyMagicLinkLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly PasswordlessSessionIssuer _sessionIssuer;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyMagicLinkLoginCommandHandler"/> class.
    /// </summary>
    public VerifyMagicLinkLoginCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IMapper mapper,
        ITwoFactorPendingTicketService twoFactorTickets,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _l = localizer;
        _auditService = auditService;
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
    /// Verifies a magic-link token and either signs the admin in or returns a multi-workspace selection.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );

        // Compute SHA256 hash of the raw token for lookup
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));

        // Resolve tenantId if provided — frontend passes this when user picks a workspace.
        // Empty/null = platform / discovery. A non-empty value that fails to decrypt is a client
        // error (never silently treated as "no tenant").
        Guid? tenantId = null;
        var explicitPlatformScope = request.IsPlatformAdmin;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null)
                return Error.Validation(ErrorCodes.InvalidId, _l["auth.invalidTenantId"]);

            if (tenantId == Guid.Empty)
            {
                tenantId = null;
                explicitPlatformScope = true;
            }
        }

        // ── Tenant-scoped (or explicitly selected platform) login ────────────────
        // When tenantId is specified or the user picked Platform Administration from the picker,
        // validate only that specific workspace.
        if (tenantId.HasValue || explicitPlatformScope)
        {
            return await VerifyForSingleTenantAsync(tokenHash, tenantId, request, ct);
        }

        // ── Platform login: multi-workspace discovery ──────────────────────────────
        // Retrieve ALL admin records sharing this token hash (non-expired).
        var allAdmins = await _adminRepository.GetAllByMagicLinkTokenHashAsync(tokenHash, ct);

        if (allAdmins.Count == 0)
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );
        }

        // Filter to healthy accounts (active + activated + tenant active and not suspended)
        var validAdmins = allAdmins
            .Where(a =>
                a.IsActive
                && a.IsAccountActivated
                && (a.Tenant is null || (a.Tenant.IsActive && !a.Tenant.IsSuspended))
            )
            .ToList();

        if (validAdmins.Count == 0)
        {
            // Token found but no account is in a usable state
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // ── Single valid workspace → authenticate directly ─────────────────────────
        if (validAdmins.Count == 1)
        {
            return await AuthenticateAdminAsync(validAdmins[0], tokenHash, request, ct);
        }

        // ── Multiple valid workspaces → return workspace picker ───────────────────
        // Token stays valid — frontend will call verify again with a chosen tenantId.
        // We do NOT consume the token here; it's consumed on the second call.
        var now = DateTime.UtcNow;
        var workspaces = validAdmins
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
                    IsPasswordVerified: true, // Magic link = credentials already verified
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
            AvailableWorkspaces: workspaces
        );
    }
}
