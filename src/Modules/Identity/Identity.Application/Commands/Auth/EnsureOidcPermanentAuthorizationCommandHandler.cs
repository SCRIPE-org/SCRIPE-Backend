using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Creates or widens a permanent OpenIddict authorization after consent enforcement completes.
/// </summary>
public sealed class EnsureOidcPermanentAuthorizationCommandHandler
    : IRequestHandler<EnsureOidcPermanentAuthorizationCommand, Result<string>>
{
    private readonly IOpenIddictAuthorizationManager _authorizationManager;

    /// <summary>
    /// Initializes a new instance of <see cref="EnsureOidcPermanentAuthorizationCommandHandler"/>.
    /// </summary>
    public EnsureOidcPermanentAuthorizationCommandHandler(
        IOpenIddictAuthorizationManager authorizationManager
    )
    {
        _authorizationManager = authorizationManager;
    }

    /// <inheritdoc />
    public async Task<Result<string>> Handle(
        EnsureOidcPermanentAuthorizationCommand request,
        CancellationToken ct
    )
    {
        if (
            request.UserId == Guid.Empty
            || string.IsNullOrWhiteSpace(request.OpenIddictApplicationId)
            || !AccountPrincipalTypes.IsValidFamily(request.PrincipalFamily)
            || (
                request.PrincipalFamily == AccountPrincipalTypes.CustomerAccount
                && (!request.TenantId.HasValue || request.TenantId.Value == Guid.Empty)
            )
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, "Invalid authorization binding.");
        }

        object? fallbackExisting = null;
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

            var scopes = await _authorizationManager.GetScopesAsync(candidate, ct);
            if (OidcAuthorizationOwnership.CoversAllScopes(scopes, request.RequestedScopes))
            {
                var existingId = await _authorizationManager.GetIdAsync(candidate, ct);
                return string.IsNullOrWhiteSpace(existingId)
                    ? Error.Problem("Failed to resolve authorization identifier.")
                    : Result<string>.Success(existingId);
            }

            fallbackExisting ??= candidate;
        }

        var tenantProperty = OidcAuthorizationOwnership.FormatTenantProperty(request.TenantId);

        if (fallbackExisting is not null)
        {
            var updateDescriptor = new OpenIddictAuthorizationDescriptor();
            await _authorizationManager.PopulateAsync(updateDescriptor, fallbackExisting, ct);
            updateDescriptor.Scopes.UnionWith(request.RequestedScopes);
            updateDescriptor.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
                JsonSerializer.SerializeToElement(tenantProperty);
            updateDescriptor.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
                JsonSerializer.SerializeToElement(request.PrincipalFamily);
            await _authorizationManager.UpdateAsync(fallbackExisting, updateDescriptor, ct);

            var updatedId = await _authorizationManager.GetIdAsync(fallbackExisting, ct);
            return string.IsNullOrWhiteSpace(updatedId)
                ? Error.Problem("Failed to resolve updated authorization identifier.")
                : Result<string>.Success(updatedId);
        }

        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = request.OpenIddictApplicationId,
            Subject = request.UserId.ToString("D"),
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent,
        };
        descriptor.Scopes.UnionWith(request.RequestedScopes);
        descriptor.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
            JsonSerializer.SerializeToElement(tenantProperty);
        descriptor.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
            JsonSerializer.SerializeToElement(request.PrincipalFamily);

        var created = await _authorizationManager.CreateAsync(descriptor, ct);
        var createdId = await _authorizationManager.GetIdAsync(created, ct);
        return string.IsNullOrWhiteSpace(createdId)
            ? Error.Problem("Failed to resolve created authorization identifier.")
            : Result<string>.Success(createdId);
    }
}
