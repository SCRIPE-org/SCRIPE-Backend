using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Completes an SSO login for the workspace the user picked. The single-use ticket created by
/// <see cref="ProcessOidcCallbackCommandHandler"/> binds the exact admin set, provider, subject and MFA facts; the
/// selected tenant can only be one of those admins, the <c>(IdentityProviderId, ProviderKey)</c> link must exist, and
/// the shared <see cref="IExternalAdminSessionService"/> applies lockout / suspension / hybrid MFA.
/// </summary>
public sealed class CompleteOidcWorkspaceSelectionCommandHandler
    : IRequestHandler<CompleteOidcWorkspaceSelectionCommand, Result<OidcAuthResult>>
{
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminRepository _adminRepository;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IExternalAdminSessionService _adminSessionService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>.
    /// </summary>
    public CompleteOidcWorkspaceSelectionCommandHandler(
        ICacheService cache,
        IIdEncryptionService idEncryption,
        IAdminRepository adminRepository,
        IExternalLoginRepository externalLoginRepository,
        IExternalAdminSessionService adminSessionService,
        ILocalizer localizer
    )
    {
        _cache = cache;
        _idEncryption = idEncryption;
        _adminRepository = adminRepository;
        _externalLoginRepository = externalLoginRepository;
        _adminSessionService = adminSessionService;
        _l = localizer;
    }

    /// <summary>
    /// Completes OIDC authentication for the selected administrator workspace.
    /// </summary>
    public async Task<Result<OidcAuthResult>> Handle(
        CompleteOidcWorkspaceSelectionCommand request,
        CancellationToken ct
    )
    {
        var cacheKey = $"sso-login-selection:{request.Token}";
        var loginData = await _cache.GetAsync<SsoTempLoginData>(cacheKey, ct);
        if (
            loginData is null
            || loginData.IdentityProviderId == Guid.Empty
            || loginData.AdminIds.Count == 0
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        // An empty TenantId is the Platform workspace (the picker sends "" for it). A NON-empty value that fails to
        // decrypt is a tampered/invalid request and must never degrade into the Platform Admin workspace.
        Guid? targetTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            targetTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (targetTenantId is null || targetTenantId == Guid.Empty)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                    )
                );
            }
        }

        var offered = await _adminRepository.GetByIdsWithTenantAsync(loginData.AdminIds, ct);
        var chosen = offered.FirstOrDefault(a =>
            a.IsActive && a.IsAccountActivated && a.TenantId == targetTenantId
        );
        if (chosen is null)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
            );
        }

        var link = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
            chosen.Id,
            loginData.IdentityProviderId,
            loginData.ProviderName,
            ct
        );
        if (
            link is null
            || !string.Equals(link.ProviderKey, loginData.ProviderKey, StringComparison.Ordinal)
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
            );
        }

        // Single use: exactly one concurrent redemption wins, replays fail.
        var claimed = await _cache.TryAddAsync(
            $"sso-login-selection-used:{request.Token}",
            new RedeemedMarker(),
            TimeSpan.FromMinutes(15),
            ct
        );
        await _cache.RemoveAsync(cacheKey, ct);
        if (!claimed)
        {
            return Result.Failure<OidcAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        await _externalLoginRepository.MarkUsedAsync(
            link.Id,
            loginData.IdentityProviderId,
            DateTime.UtcNow,
            ct
        );

        var outcome = await _adminSessionService.CompleteLoginAsync(
            chosen.Id,
            source: "oidc",
            trustIdpMfa: loginData.TrustIdpMfa,
            mfaSatisfied: loginData.MfaSatisfied,
            staySignedIn: loginData.StaySignedIn,
            request.IpAddress,
            ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<OidcAuthResult>(outcome.Error);

        return OidcAuthResult.FromExternalLogin(
            outcome.Value,
            loginData.ProviderName,
            loginData.Email
        );
    }

    private sealed class RedeemedMarker
    {
        public bool Used { get; set; } = true;
    }
}
