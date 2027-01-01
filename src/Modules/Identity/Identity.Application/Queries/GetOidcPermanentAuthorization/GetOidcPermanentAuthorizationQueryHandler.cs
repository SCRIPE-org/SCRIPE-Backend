using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Services;
using OpenIddict.Abstractions;

namespace Identity.Application.Queries.GetOidcPermanentAuthorization;

/// <summary>
/// Resolves existing permanent OpenIddict authorization status without exposing manager logic to controllers.
/// </summary>
public sealed class GetOidcPermanentAuthorizationQueryHandler
    : IRequestHandler<GetOidcPermanentAuthorizationQuery, Result<OidcPermanentAuthorizationStatusDto>>
{
    private readonly IOpenIddictAuthorizationManager _authorizationManager;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcPermanentAuthorizationQueryHandler"/>.
    /// </summary>
    public GetOidcPermanentAuthorizationQueryHandler(
        IOpenIddictAuthorizationManager authorizationManager
    )
    {
        _authorizationManager = authorizationManager;
    }

    /// <inheritdoc />
    public async Task<Result<OidcPermanentAuthorizationStatusDto>> Handle(
        GetOidcPermanentAuthorizationQuery request,
        CancellationToken ct
    )
    {
        if (request.UserId == Guid.Empty || string.IsNullOrWhiteSpace(request.OpenIddictApplicationId))
        {
            return Result<OidcPermanentAuthorizationStatusDto>.Success(
                new OidcPermanentAuthorizationStatusDto(false, false, null)
            );
        }

        string? fallbackAuthId = null;
        await foreach (
            var candidate in _authorizationManager.FindAsync(
                subject: request.UserId.ToString("D"),
                client: request.OpenIddictApplicationId,
                status: OpenIddictConstants.Statuses.Valid,
                type: OpenIddictConstants.AuthorizationTypes.Permanent,
                scopes: null,
                cancellationToken: ct
            )
        )
        {
            var subject = await _authorizationManager.GetSubjectAsync(candidate, ct);
            var properties = await _authorizationManager.GetPropertiesAsync(candidate, ct);
            if (
                !OidcAuthorizationOwnership.Matches(
                    subject,
                    properties,
                    request.UserId,
                    request.PrincipalFamily,
                    request.TenantId
                )
            )
            {
                continue;
            }

            var authId = await _authorizationManager.GetIdAsync(candidate, ct);
            var scopes = await _authorizationManager.GetScopesAsync(candidate, ct);
            if (OidcAuthorizationOwnership.CoversAllScopes(scopes, request.RequestedScopes))
            {
                return Result<OidcPermanentAuthorizationStatusDto>.Success(
                    new OidcPermanentAuthorizationStatusDto(true, true, authId)
                );
            }

            fallbackAuthId ??= authId;
        }

        return Result<OidcPermanentAuthorizationStatusDto>.Success(
            new OidcPermanentAuthorizationStatusDto(
                fallbackAuthId is not null,
                false,
                fallbackAuthId
            )
        );
    }
}
