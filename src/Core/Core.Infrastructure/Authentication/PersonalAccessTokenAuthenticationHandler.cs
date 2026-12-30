using System.Security.Claims;
using System.Text.Encodings.Web;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Authentication;

/// <summary>
/// ASP.NET Core authentication handler that validates <c>Authorization: Bearer scr_pat_...</c>
/// Personal Access Tokens via <see cref="IPersonalAccessTokenAuthenticator"/> and issues a least-privilege
/// <see cref="ClaimsPrincipal"/> carrying intersected <c>pat_scope</c> claims.
/// </summary>
public sealed class PersonalAccessTokenAuthenticationHandler
    : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>Initializes a new instance of <see cref="PersonalAccessTokenAuthenticationHandler"/>.</summary>
    public PersonalAccessTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    )
        : base(options, logger, encoder) { }

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authHeader = Request.Headers.Authorization.FirstOrDefault();
        if (
            string.IsNullOrWhiteSpace(authHeader)
            || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        )
        {
            return AuthenticateResult.NoResult();
        }

        var rawToken = authHeader["Bearer ".Length..].Trim();
        if (!rawToken.StartsWith(PersonalAccessTokenDefaults.TokenPrefix, StringComparison.Ordinal))
        {
            return AuthenticateResult.NoResult();
        }

        var authenticator = Context.RequestServices.GetService<IPersonalAccessTokenAuthenticator>();
        if (authenticator is null)
        {
            return AuthenticateResult.Fail(
                "Personal access token authentication is not configured."
            );
        }

        var clientIp = Context.Connection.RemoteIpAddress?.ToString();
        var outcome = await authenticator.AuthenticateAsync(
            rawToken,
            clientIp,
            Context.RequestAborted
        );

        if (!outcome.IsValid || outcome.UserId == Guid.Empty)
        {
            return AuthenticateResult.Fail(
                outcome.FailureReason ?? "Invalid or revoked personal access token."
            );
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, outcome.UserId.ToString()),
            new(ClaimTypes.Name, outcome.Username),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
            new("operational_user", "true"),
            new("auth_method", "pat"),
            new("pat_id", outcome.PatId.ToString()),
        };

        if (outcome.TenantId.HasValue && outcome.TenantId.Value != Guid.Empty)
        {
            claims.Add(new Claim("tenantId", outcome.TenantId.Value.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(outcome.HierarchyPath))
        {
            claims.Add(new Claim("hierarchy_path", outcome.HierarchyPath));
        }

        if (outcome.EffectivePermissions is not null)
        {
            foreach (var scope in outcome.EffectivePermissions)
            {
                if (
                    !string.IsNullOrWhiteSpace(scope)
                    && scope != "*"
                    && !scope.EndsWith(".*", StringComparison.Ordinal)
                )
                {
                    claims.Add(new Claim("pat_scope", scope.Trim()));
                }
            }
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
