using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using OpenIddict.Abstractions;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Returns active permanent OAuth/OIDC authorizations belonging strictly to the signed-in
/// principal (<c>Subject + PrincipalType + Home TenantId</c>).
/// </summary>
public sealed class GetAccountAppAuthorizationsQueryHandler
    : IRequestHandler<GetAccountAppAuthorizationsQuery, Result<IReadOnlyList<AccountAppAuthorizationDto>>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountAppAuthorizationsQueryHandler"/>.
    /// </summary>
    public GetAccountAppAuthorizationsQueryHandler(
        ICurrentUser currentUser,
        IOpenIddictAuthorizationManager authorizationManager,
        IOpenIddictApplicationManager applicationManager,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _currentUser = currentUser;
        _authorizationManager = authorizationManager;
        _applicationManager = applicationManager;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AccountAppAuthorizationDto>>> Handle(
        GetAccountAppAuthorizationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid subjectId || subjectId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication is required.");

        var principalType = _currentUser.IsOperationalUser
            ? AccountPrincipalTypes.User
            : AccountPrincipalTypes.CustomerAccount;
        var callerTenantId = _currentUser.ClaimTenantId;

        if (
            principalType == AccountPrincipalTypes.CustomerAccount
            && (!callerTenantId.HasValue || callerTenantId.Value == Guid.Empty)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "A valid tenant context is required for customer account authorizations."
            );
        }

        var results = new List<AccountAppAuthorizationDto>();
        var appCache = new Dictionary<string, (string ClientId, string? DisplayName)>(
            StringComparer.Ordinal
        );

        // OpenIddict's EF Core store is classified as PlatformOnly. Elevate ONLY after
        // resolving the caller's immutable identity and strictly filter every row by
        // Subject + PrincipalType + ClaimTenantId below.
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "GetAccountAppAuthorizations.OpenIddictStore"
            )
        )
        {
            await foreach (
                var authorization in _authorizationManager.FindBySubjectAsync(
                    subjectId.ToString("D"),
                    ct
                )
            )
            {
                var status = await _authorizationManager.GetStatusAsync(authorization, ct);
                if (!string.Equals(status, OpenIddictConstants.Statuses.Valid, StringComparison.Ordinal))
                    continue;

                var type = await _authorizationManager.GetTypeAsync(authorization, ct);
                if (
                    !string.Equals(
                        type,
                        OpenIddictConstants.AuthorizationTypes.Permanent,
                        StringComparison.Ordinal
                    )
                )
                {
                    continue;
                }

                var subject = await _authorizationManager.GetSubjectAsync(authorization, ct);
                var properties = await _authorizationManager.GetPropertiesAsync(authorization, ct);
                if (
                    !OidcAuthorizationOwnership.Matches(
                        subject,
                        properties,
                        subjectId,
                        principalType,
                        callerTenantId
                    )
                )
                {
                    continue;
                }

                var authId = await _authorizationManager.GetIdAsync(authorization, ct);
                if (string.IsNullOrWhiteSpace(authId))
                    continue;

                var appId = await _authorizationManager.GetApplicationIdAsync(authorization, ct);
                if (string.IsNullOrWhiteSpace(appId))
                    continue;

                if (!appCache.TryGetValue(appId, out var appMeta))
                {
                    var app = await _applicationManager.FindByIdAsync(appId, ct);
                    var clientId = app is null
                        ? string.Empty
                        : await _applicationManager.GetClientIdAsync(app, ct) ?? string.Empty;
                    var displayName = app is null
                        ? null
                        : await _applicationManager.GetDisplayNameAsync(app, ct);
                    appMeta = (clientId, displayName);
                    appCache[appId] = appMeta;
                }

                if (string.IsNullOrWhiteSpace(appMeta.ClientId))
                    continue;

                var scopes = await _authorizationManager.GetScopesAsync(authorization, ct);
                var createdAt = await _authorizationManager.GetCreationDateAsync(authorization, ct);

                results.Add(
                    new AccountAppAuthorizationDto(
                        authId,
                        appMeta.ClientId,
                        appMeta.DisplayName,
                        scopes.OrderBy(s => s, StringComparer.Ordinal).ToList(),
                        createdAt?.UtcDateTime,
                        callerTenantId.HasValue && callerTenantId.Value != Guid.Empty
                            ? callerTenantId.Value.ToString("D")
                            : null
                    )
                );
            }
        }

        IReadOnlyList<AccountAppAuthorizationDto> ordered = results
            .OrderByDescending(r => r.CreatedAtUtc ?? DateTime.MinValue)
            .ThenBy(r => r.DisplayName ?? r.ClientId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result<IReadOnlyList<AccountAppAuthorizationDto>>.Success(ordered);
    }
}
