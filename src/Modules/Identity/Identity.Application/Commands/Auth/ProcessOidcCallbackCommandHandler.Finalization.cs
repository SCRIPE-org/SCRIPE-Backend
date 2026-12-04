using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Callback ticket binding and metadata attachment helpers for <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private async Task<Result<OidcAuthResult>> FinalizeCallbackResultAsync(
        Result<OidcAuthResult> result,
        OidcUserInfo userInfo,
        string encryptedProviderId,
        CancellationToken ct
    )
    {
        var attached = AttachTicketMetadata(result, userInfo, encryptedProviderId);
        if (
            attached.IsSuccess
            && attached.Value.Requires2FA
            && !string.IsNullOrWhiteSpace(attached.Value.TwoFactorPendingToken)
            && (
                !string.IsNullOrWhiteSpace(attached.Value.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(attached.Value.BrowserBindingHash)
            )
            && _twoFactorTickets is not null
        )
        {
            await _twoFactorTickets.BindReturnContextAsync(
                attached.Value.TwoFactorPendingToken,
                attached.Value.ReturnOrigin,
                ReturnPathSanitizer.Sanitize(attached.Value.ReturnPath, "/"),
                attached.Value.BrowserBindingHash,
                ct
            );
        }

        return attached;
    }

    private static Result<OidcAuthResult> AttachTicketMetadata(
        Result<OidcAuthResult> result,
        OidcUserInfo userInfo,
        string encryptedProviderId
    )
    {
        if (result.IsFailure)
            return result;

        var val = result.Value;
        var keepPrincipalTenant =
            !val.RequiresWorkspaceSelection && !val.NoLinkedAccount && !val.Linked;
        return val with
        {
            ProviderKey = val.ProviderKey ?? userInfo.Subject,
            IdentityProviderId = val.IdentityProviderId ?? encryptedProviderId,
            ReturnOrigin = val.ReturnOrigin ?? userInfo.ReturnOrigin,
            ReturnPath = val.ReturnPath ?? userInfo.ReturnPath,
            TargetTenantId = keepPrincipalTenant
                ? val.TargetTenantId
                : val.TargetTenantId ?? userInfo.TargetTenantId,
            TargetTenantCode = keepPrincipalTenant
                ? val.TargetTenantCode
                : val.TargetTenantCode ?? userInfo.TargetTenantCode,
            ExpectedLinkAdminId = val.ExpectedLinkAdminId ?? userInfo.LinkAdminId,
            BrowserBindingHash = val.BrowserBindingHash ?? userInfo.BrowserBindingHash,
        };
    }
}
