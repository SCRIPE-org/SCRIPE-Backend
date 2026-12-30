using System.Security.Cryptography;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Multi-workspace picker creation and explicit <c>purpose == "link"</c> handling for
/// <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private const int WorkspaceTicketMinutes = 15;

    private async Task<Result<OidcAuthResult>> CreateWorkspaceSelectionResultAsync(
        List<Identity.Domain.Entities.User> users,
        OidcUserInfo userInfo,
        string encryptedProviderId,
        bool staySignedIn,
        CancellationToken ct
    )
    {
        var tempToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var tokenHash = ExternalAuthTokenHash.Hash(tempToken);

        await _cache.SetAsync(
            $"auth:ext-ws-select:{tokenHash}",
            new SsoTempLoginData
            {
                Email = userInfo.Email ?? string.Empty,
                ProviderName = userInfo.ProviderName,
                ProviderKey = userInfo.Subject,
                ProviderId = encryptedProviderId,
                IdentityProviderId = userInfo.IdentityProviderId,
                UserIds = users.Select(a => a.Id).ToList(),
                TrustIdpMfa = userInfo.TrustIdpMfa,
                MfaSatisfied = userInfo.MfaSatisfied,
                StaySignedIn = staySignedIn,
                ReturnOrigin = userInfo.ReturnOrigin,
                ReturnPath = userInfo.ReturnPath,
                Protocol = userInfo.Protocol,
                TargetTenantCode = userInfo.TargetTenantCode,
                BrowserBindingHash = userInfo.BrowserBindingHash,
            },
            TimeSpan.FromMinutes(WorkspaceTicketMinutes),
            ct
        );

        var workspaces = users
            .Select(a => new OidcWorkspaceDto(
                TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                TenantCode: a.Tenant?.Code ?? "",
                TenantName: a.Tenant?.Name
                    ?? (a.TenantId == null ? _l["auth.platformManagement"] : "Unknown"),
                LogoUrl: a.Tenant?.Settings?.LogoUrl,
                IsPlatformUser: a.TenantId == null,
                IsActivated: a.IsAccountActivated,
                IsDisabled: false,
                IsPasswordVerified: true
            ))
            .ToList();

        return new OidcAuthResult(
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces,
            Type: AccountPrincipalTypes.User,
            Token: tempToken,
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            ProviderKey: userInfo.Subject,
            IdentityProviderId: encryptedProviderId,
            StaySignedIn: staySignedIn
        );
    }

    /// <summary>
    /// Completes a Sudo-gated account link. The target user comes exclusively from the server-side state ticket
    /// (<c>LinkUserId</c>/<c>LinkTenantId</c>) — never from the callback request — and no tokens are issued.
    /// </summary>
    private async Task<Result<OidcAuthResult>> LinkExternalIdentityAsync(
        OidcUserInfo userInfo,
        ProcessOidcCallbackCommand request,
        CancellationToken ct
    )
    {
        Result<OidcAuthResult> Failure(string key) =>
            Result.Failure<OidcAuthResult>(Error.Validation(ErrorCodes.ValidationFailed, _l[key]));

        if (!userInfo.EnabledForOperationalUsers)
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );

        if (userInfo.LinkUserId is not { } userId)
            return Failure("sso.linkTargetUnavailable");

        if (
            request.RequireAuthenticatedLinkCaller
            && (
                !request.AuthenticatedCallerId.HasValue
                || request.AuthenticatedCallerId.Value != userId
            )
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var user = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
        if (
            user is null
            || user.IsDeleted
            || !user.IsActive
            || !user.IsAccountActivated
            || user.TenantId != userInfo.LinkTenantId
            // A tenant-registered IdP may only be linked to users of that same tenant.
            || (userInfo.TenantId.HasValue && userInfo.TenantId != user.TenantId)
        )
        {
            return Failure("sso.linkTargetUnavailable");
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                userInfo.TenantId,
                user.TenantId,
                user.Tenant,
                _tenantRepository,
                ct,
                userInfo.ProviderName,
                _idpRepository
            )
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var bySubject = await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
            userInfo.IdentityProviderId,
            userInfo.Subject,
            ct
        );
        if (bySubject.Any(l => l.UserId != user.Id))
            return Failure("sso.identityLinkedElsewhere");

        var legacySubject = await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
            userInfo.ProviderName,
            userInfo.Subject,
            ct
        );
        if (legacySubject.Any(l => l.UserId != user.Id))
            return Failure("sso.identityLinkedElsewhere");

        var mine = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
            user.Id,
            userInfo.IdentityProviderId,
            userInfo.ProviderName,
            ct
        );
        if (
            mine is not null
            && !string.Equals(mine.ProviderKey, userInfo.Subject, StringComparison.Ordinal)
        )
            return Failure("sso.subjectMismatch");

        if (mine is null && !request.DeferLinkCommit)
        {
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    UserId = user.Id,
                    ProviderName = userInfo.ProviderName,
                    IdentityProviderId = userInfo.IdentityProviderId,
                    ProviderKey = userInfo.Subject,
                    Email = userInfo.Email,
                    DisplayName = userInfo.Name,
                    LinkedAt = DateTime.UtcNow,
                },
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);
        }

        var targetTenantCode = await ExternalProviderTenantPolicy.ResolveTenantCodeAsync(
            user.TenantId,
            user.Tenant,
            _tenantRepository,
            ct
        );

        return new OidcAuthResult(
            RequiresWorkspaceSelection: false,
            Type: AccountPrincipalTypes.User,
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            Name: userInfo.Name,
            Linked: true,
            TargetTenantId: user.TenantId,
            TargetTenantCode: targetTenantCode,
            ExpectedLinkUserId: user.Id,
            DeferExternalLinkCommit: request.DeferLinkCommit && mine is null,
            RawIdentityProviderId: userInfo.IdentityProviderId
        );
    }
}
