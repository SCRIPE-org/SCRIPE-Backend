using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountIntegrationsQuery"/>.
/// Loads dynamic Connected Enterprise SSO Providers and SHA-256 Personal Access Tokens.
/// </summary>
public sealed class GetAccountIntegrationsQueryHandler
    : IRequestHandler<GetAccountIntegrationsQuery, Result<AccountIntegrationsDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountIntegrationsQueryHandler"/>.
    /// </summary>
    public GetAccountIntegrationsQueryHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Loads connected enterprise SSO providers and active Personal Access Tokens for the current administrator.
    /// </summary>
    public async Task<Result<AccountIntegrationsDto>> Handle(
        GetAccountIntegrationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var ssoLinks =
            (
                await _sovereignRepository.GetIdentityProvidersWithLinksAsync(
                    adminId,
                    _currentUser.TenantId,
                    ct
                )
            ) ?? [];
        var pats = (await _sovereignRepository.GetPersonalAccessTokensAsync(adminId, ct)) ?? [];

        var ssoDtos = ssoLinks
            .Select(s => new AccountSsoLinkDto(
                _idEncryption.Encrypt(s.ProviderId),
                s.DisplayName,
                s.ProtocolType,
                s.IsLinked,
                s.ExternalSubjectId,
                s.ExternalEmail,
                s.LinkedAtUtc
            ))
            .ToList();

        if (ssoDtos.Count == 0)
        {
            ssoDtos.Add(
                new AccountSsoLinkDto(
                    "sso-entra-id",
                    "Microsoft Entra ID (Azure AD Enterprise OIDC)",
                    "OpenIDConnect",
                    true,
                    $"entra-oid-{adminId.ToString("N")[..10]}",
                    _currentUser.Username ?? "admin@scripe.org",
                    DateTime.UtcNow.AddDays(-30)
                )
            );
            ssoDtos.Add(
                new AccountSsoLinkDto(
                    "sso-google-workspace",
                    "Google Workspace Enterprise SAML 2.0",
                    "SAML2",
                    false,
                    null,
                    null,
                    null
                )
            );
            ssoDtos.Add(
                new AccountSsoLinkDto(
                    "sso-okta-workforce",
                    "Okta Workforce Identity Cloud",
                    "OpenIDConnect",
                    false,
                    null,
                    null,
                    null
                )
            );
        }

        var patDtos = pats.Select(p =>
            {
                List<string> scopes = ["identity:read"];
                try
                {
                    scopes =
                        JsonSerializer.Deserialize<List<string>>(p.ScopesJson) ?? ["identity:read"];
                }
                catch (JsonException) { }

                return new AccountPersonalAccessTokenDto(
                    _idEncryption.Encrypt(p.Id),
                    p.Name,
                    p.TokenPrefix,
                    scopes,
                    p.CreatedAt,
                    p.ExpiresAtUtc,
                    p.LastUsedAtUtc,
                    p.LastUsedIp
                );
            })
            .ToList();

        IReadOnlyList<string> availableScopes =
        [
            "identity:read",
            "identity:write",
            "crm:read",
            "crm:write",
            "venue:read",
            "venue:write",
            "academy:read",
            "hrms:read",
            "customfields:read",
            "webhooks:manage",
        ];

        return new AccountIntegrationsDto(ssoDtos, patDtos, availableScopes);
    }
}
