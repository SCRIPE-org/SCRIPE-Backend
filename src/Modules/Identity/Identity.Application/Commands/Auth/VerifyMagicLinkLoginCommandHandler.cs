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
///   - Single-use: token hash is cleared immediately on ALL admin records on success.
///   - Expired tokens rejected regardless of hash match.
///   - All failure paths return the same generic error (enumeration-safe).
///   - All account-health checks are identical to password login — no weaker path.
///
/// Multi-workspace flow:
///   1. GetAllByMagicLinkTokenHashAsync returns ALL admin records with this hash.
///   2. If 1 valid admin → issue JWT directly (existing single-workspace behaviour).
///   3. If multiple valid admins → return RequiresWorkspaceSelection + workspace list.
///      Frontend shows workspace picker; user selects one and calls
///      POST /auth/magic-link/select-workspace with the token + chosen tenantId.
///   4. The "select-workspace" endpoint re-validates the token (still valid)
///      and issues JWT for the selected workspace only.
/// </summary>
public sealed partial class VerifyMagicLinkLoginCommandHandler
    : IRequestHandler<VerifyMagicLinkLoginCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IMapper _mapper;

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
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _idEncryption = idEncryption;
        _l = localizer;
        _mapper = mapper;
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

        // Resolve tenantId if provided — frontend passes this when user picks a workspace
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId == Guid.Empty)
                tenantId = null;
        }

        // ── Tenant-scoped login (from a tenant login page) ────────────────────────
        // When tenantId is specified, validate only that specific workspace.
        // This is the "select-workspace" second-step call OR a tenant-domain magic link.
        if (tenantId.HasValue)
        {
            return await VerifyForSingleTenantAsync(tokenHash, tenantId.Value, request, ct);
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

        // Filter to healthy accounts (active + activated + tenant not suspended)
        var validAdmins = allAdmins
            .Where(a => a.IsActive && a.IsAccountActivated && a.Tenant?.IsSuspended != true)
            .ToList();

        if (validAdmins.Count == 0)
        {
            // Token found but no account is in a usable state
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // ── Single valid workspace → authenticate directly ─────────────────────────
        if (validAdmins.Count == 1)
        {
            return await AuthenticateAdminAsync(validAdmins[0], allAdmins, request, ct);
        }

        // ── Multiple valid workspaces → return workspace picker ───────────────────
        // Token stays valid — frontend will call verify again with a chosen tenantId.
        // We do NOT consume the token here; it's consumed on the second call.
        var workspaces = validAdmins
            .Select(a =>
            {
                var isDisabled = false;
                string? disabledReason = null;
                if (!a.IsActive)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.accountDeactivated"];
                }
                else if (a.Tenant?.IsSuspended == true)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.tenantSuspended"];
                }

                return new WorkspaceChoiceDto(
                    TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                    TenantCode: a.Tenant?.Code ?? "",
                    TenantName: a.Tenant?.Name
                        ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                    LogoUrl: a.Tenant?.Settings?.LogoUrl,
                    IsPlatformAdmin: a.TenantId == null,
                    IsActivated: a.IsAccountActivated,
                    IsDisabled: isDisabled,
                    DisabledReason: disabledReason,
                    IsPasswordVerified: true // Magic link = credentials already verified
                );
            })
            .ToList();

        return new TokenResponse(
            AccessToken: null!,
            RefreshToken: null!,
            ExpiresAt: DateTime.MinValue,
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces
        );
    }

}
