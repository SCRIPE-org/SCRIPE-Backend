using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Services;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Validation;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Enforces downstream OpenIddict access-token revocation checks on protected API endpoints.
/// Runs after <see cref="OpenIddictValidationHandlers.ValidateAccessToken"/> and fails closed
/// on missing authorization bindings (for user/customer principals), cache stamps, revoked or
/// mismatched OpenIddict authorization records, inactive accounts/tenants, and store/cache outages.
/// </summary>
public sealed class OpenIddictAuthorizationValidationHandler
    : IOpenIddictValidationHandler<OpenIddictValidationEvents.ProcessAuthenticationContext>
{
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly ICacheService _cache;
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<OpenIddictAuthorizationValidationHandler> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="OpenIddictAuthorizationValidationHandler"/>.
    /// </summary>
    public OpenIddictAuthorizationValidationHandler(
        IOpenIddictAuthorizationManager authorizationManager,
        ICacheService cache,
        IdentityDbContext dbContext,
        ILogger<OpenIddictAuthorizationValidationHandler> logger
    )
    {
        _authorizationManager = authorizationManager;
        _cache = cache;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Descriptor registering this handler immediately after OpenIddict access-token validation.
    /// </summary>
    public static OpenIddictValidationHandlerDescriptor Descriptor { get; } =
        OpenIddictValidationHandlerDescriptor
            .CreateBuilder<OpenIddictValidationEvents.ProcessAuthenticationContext>()
            .UseScopedHandler<OpenIddictAuthorizationValidationHandler>()
            .SetOrder(OpenIddictValidationHandlers.ValidateAccessToken.Descriptor.Order + 500)
            .SetType(OpenIddictValidationHandlerType.Custom)
            .Build();

    /// <inheritdoc />
    public async ValueTask HandleAsync(
        OpenIddictValidationEvents.ProcessAuthenticationContext context
    )
    {
        var principal = context.AccessTokenPrincipal;
        if (principal is null)
            return;

        var httpContext = context.Transaction.GetHttpRequest()?.HttpContext;
        var ct = httpContext?.RequestAborted ?? CancellationToken.None;

        var hasPrincipalType = principal.HasClaim(c => c.Type == AccountPrincipalTypes.ClaimName);
        var hasOperationalFlag = principal.HasClaim(c => c.Type == "operational_user");
        var authorizationId = principal.GetAuthorizationId();

        if (string.IsNullOrWhiteSpace(authorizationId))
        {
            // User and CustomerAccount delegated tokens must always carry a durable authorization binding.
            // Reject if either principal_type or operational_user is present without oi_au_id so a
            // partial/malformed principal can never bypass authorization revocation checks.
            // Pure client_credentials tokens carry neither claim and no authorization id.
            if (hasPrincipalType || hasOperationalFlag)
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The access token is missing a required authorization binding."
                );
            }

            return;
        }

        if (!AccountPrincipalTypes.TryReadSessionPrincipal(principal, out var isOperationalUser))
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "The access token has an invalid or missing account principal type."
            );
            return;
        }

        var subjectRaw =
            principal.GetClaim(OpenIddictConstants.Claims.Subject)
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(subjectRaw, out var subjectId) || subjectId == Guid.Empty)
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "The access token is missing a valid subject identifier."
            );
            return;
        }

        if (principal.HasClaim(c => c.Type == "tenant_id"))
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "The access token contains a disallowed tenant claim."
            );
            return;
        }

        var tenantClaims = principal.FindAll("tenantId").ToArray();
        Guid? claimTenantId = null;
        if (tenantClaims.Length > 1)
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "The access token contains duplicate tenant claims."
            );
            return;
        }

        if (tenantClaims.Length == 1)
        {
            if (
                !Guid.TryParse(tenantClaims[0].Value, out var parsedTenantId)
                || parsedTenantId == Guid.Empty
            )
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The access token contains an invalid tenant claim."
                );
                return;
            }

            claimTenantId = parsedTenantId;
        }

        if (!isOperationalUser && (!claimTenantId.HasValue || claimTenantId.Value == Guid.Empty))
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "Customer account tokens require a valid tenant claim."
            );
            return;
        }

        var principalFamily = isOperationalUser
            ? AccountPrincipalTypes.User
            : AccountPrincipalTypes.CustomerAccount;

        // 1. Fast-reject distributed revocation stamp (fail closed on cache outage).
        try
        {
            if (
                await _cache.ExistsAsync(
                    OidcGrantConstants.RevokedAuthorizationCacheKey(authorizationId),
                    ct
                )
            )
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The authorization associated with this token has been withdrawn."
                );
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to verify OIDC authorization revocation cache for authorization {AuthorizationId}.",
                authorizationId
            );
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "Authorization revocation status could not be verified."
            );
            return;
        }

        // 2. Authoritative live OpenIddict store + account/tenant check under narrow PreAuthLookup elevation.
        try
        {
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.PreAuthLookup,
                "OpenIddictValidation.AuthorizationRevocationCheck"
            );

            var authorization = await _authorizationManager.FindByIdAsync(authorizationId, ct);
            if (authorization is null)
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The authorization associated with this token is no longer valid."
                );
                return;
            }

            var status = await _authorizationManager.GetStatusAsync(authorization, ct);
            var subject = await _authorizationManager.GetSubjectAsync(authorization, ct);
            var properties = await _authorizationManager.GetPropertiesAsync(authorization, ct);

            if (
                !string.Equals(status, OpenIddictConstants.Statuses.Valid, StringComparison.Ordinal)
                || !OidcAuthorizationOwnership.Matches(
                    subject,
                    properties,
                    subjectId,
                    principalFamily,
                    claimTenantId
                )
            )
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The authorization associated with this token has been revoked or does not match the token principal."
                );
                return;
            }

            var active = await DependencyInjection.IsPrincipalActiveAsync(
                _dbContext,
                subjectId,
                isOperationalUser,
                claimTenantId,
                ct
            );
            if (!active)
            {
                context.Reject(
                    error: OpenIddictConstants.Errors.InvalidToken,
                    description: "The account or tenant associated with this token is no longer active."
                );
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to validate live OIDC authorization {AuthorizationId}.",
                authorizationId
            );
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidToken,
                description: "Authorization status could not be verified."
            );
            return;
        }

        // Stamp delegated OAuth/OIDC auth_method as defense-in-depth so delegated tokens
        // can never masquerade as first-party interactive sessions or bypass auth-method guards.
        if (principal.Identity is ClaimsIdentity identity)
        {
            foreach (var existingAuthMethod in identity.FindAll("auth_method").ToArray())
            {
                identity.RemoveClaim(existingAuthMethod);
            }

            identity.AddClaim(new Claim("auth_method", OidcGrantConstants.DelegatedAuthMethod));

            if (!identity.HasClaim(c => c.Type == ClaimTypes.NameIdentifier))
            {
                identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, subjectId.ToString("D")));
            }

            var nameClaim = principal.GetClaim(OpenIddictConstants.Claims.Name);
            if (
                !string.IsNullOrWhiteSpace(nameClaim)
                && !identity.HasClaim(c => c.Type == ClaimTypes.Name)
            )
            {
                identity.AddClaim(new Claim(ClaimTypes.Name, nameClaim));
            }
        }
    }
}
