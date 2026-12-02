using System.Text.Json;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development OAuth/OIDC client application seeding for <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedOAuthApplicationsAsync(
        IdentityDbContext context,
        IOpenIddictApplicationManager? applicationManager,
        ILogger logger,
        CancellationToken ct
    )
    {
        var apps = new[]
        {
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "SCRIPE Coach Mobile App",
                ClientId = "scripe-coach-mobile",
                ClientType = "public",
                RedirectUrisJson = "[\"scripe-coach://oauth/callback\"]",
                PostLogoutRedirectUrisJson = "[\"scripe-coach://oauth/logout\"]",
                AllowedScopes = "openid profile email offline_access roles",
                AllowedGrantTypes = "authorization_code refresh_token",
                Protocol = "oidc",
                TenantId = null,
                RequireConsent = false,
                RequirePkce = true,
                Description =
                    "Official native mobile client for coaches and pitch-side evaluators.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "SCRIPE Athlete & Parent Portal",
                ClientId = "scripe-athlete-portal",
                ClientType = "public",
                RedirectUrisJson =
                    "[\"http://localhost:3000/auth/callback\",\"https://portal.scripe.local/auth/callback\"]",
                PostLogoutRedirectUrisJson = "[\"http://localhost:3000/auth/logout\"]",
                AllowedScopes = "openid profile email offline_access",
                AllowedGrantTypes = "authorization_code refresh_token",
                Protocol = "oidc",
                TenantId = null,
                RequireConsent = false,
                RequirePkce = true,
                Description =
                    "Web portal for registered athletes to inspect schedules and manage enrollments.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "Al Ahly Turnstile Access Gate SDK",
                ClientId = "ahly-turnstile-sdk",
                ClientSecretHash = "****" + DevTurnstileSecret[^8..],
                ClientType = "confidential",
                RedirectUrisJson = "[]",
                PostLogoutRedirectUrisJson = "[]",
                AllowedScopes = "venue.access turnstile.verify",
                AllowedGrantTypes = "client_credentials",
                Protocol = "oidc",
                TenantId = DevSeedConstants.AhlyTenantId,
                RequireConsent = false,
                RequirePkce = false,
                Description = "Automated gate controller integration for Al Ahly training grounds.",
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
        };

        foreach (var app in apps)
        {
            var existing = await context
                .OAuthApplications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.ClientId == app.ClientId, ct);

            var openIddictApp = applicationManager is null
                ? null
                : await applicationManager.FindByClientIdAsync(app.ClientId, ct);

            // The custom domain row and the OpenIddict application MUST share one id (the admin
            // CRUD handlers address OpenIddict by the domain id). A row without its OpenIddict
            // twin cannot authorize anything, so physically remove the orphaned row first (EF's
            // soft-delete interceptor would otherwise keep ClientId occupied under the unfiltered
            // IX_o_auth_applications_client_id unique index).
            if (existing is not null && applicationManager is not null && openIddictApp is null)
            {
                if (context.Database.IsRelational())
                {
                    await context
                        .OAuthApplications.IgnoreQueryFilters()
                        .Where(x => x.Id == existing.Id)
                        .ExecuteDeleteAsync(ct);
                    context.Entry(existing).State = EntityState.Detached;
                }
                else
                {
                    context.OAuthApplications.Remove(existing);
                    await context.SaveChangesAsync(ct);
                }
                existing = null;
            }

            if (existing is not null)
            {
                if (existing.IsDeleted)
                {
                    existing.IsDeleted = false;
                    existing.DeletedAt = null;
                    existing.DeletedBy = null;
                    existing.IsActive = true;
                    await context.SaveChangesAsync(ct);
                }
                continue;
            }

            if (applicationManager is not null)
            {
                var targetOpenIddictApp =
                    openIddictApp
                    ?? await applicationManager.CreateAsync(
                        BuildOpenIddictDescriptor(
                            app,
                            app.ClientType == "confidential" ? DevTurnstileSecret : null
                        ),
                        ct
                    );
                var createdId = await applicationManager.GetIdAsync(targetOpenIddictApp, ct);
                if (Guid.TryParse(createdId, out var parsed))
                    app.Id = parsed;
            }

            await context.OAuthApplications.AddAsync(app, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded OAuthApplication: {DisplayName} ({ClientId})",
                app.DisplayName,
                app.ClientId
            );
        }
    }

    /// <summary>Development-only confidential client secret for the seeded turnstile SDK app.</summary>
    private const string DevTurnstileSecret = "dev-turnstile-sdk-client-secret";

    private static OpenIddictApplicationDescriptor BuildOpenIddictDescriptor(
        OAuthApplication app,
        string? plainSecret
    )
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = app.ClientId,
            ClientSecret = plainSecret,
            ClientType = app.ClientType,
            DisplayName = app.DisplayName,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.Endpoints.EndSession,
                OpenIddictConstants.Permissions.Endpoints.Revocation,
                OpenIddictConstants.Permissions.Endpoints.Introspection,
            },
        };

        var grantTypes = (app.AllowedGrantTypes ?? "authorization_code").Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries
        );
        foreach (var gt in grantTypes)
        {
            switch (gt)
            {
                case "authorization_code":
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode
                    );
                    descriptor.Permissions.Add(OpenIddictConstants.Permissions.ResponseTypes.Code);
                    break;
                case "client_credentials":
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.ClientCredentials
                    );
                    break;
                case "refresh_token":
                    descriptor.Permissions.Add(
                        OpenIddictConstants.Permissions.GrantTypes.RefreshToken
                    );
                    break;
            }
        }

        foreach (
            var scope in (app.AllowedScopes ?? "openid profile email").Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries
            )
        )
        {
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + scope);
        }

        foreach (
            var uri in JsonSerializer.Deserialize<string[]>(app.RedirectUrisJson ?? "[]") ?? []
        )
        {
            if (Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
                descriptor.RedirectUris.Add(parsed);
        }

        foreach (
            var uri in JsonSerializer.Deserialize<string[]>(app.PostLogoutRedirectUrisJson ?? "[]")
                ?? []
        )
        {
            if (Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
                descriptor.PostLogoutRedirectUris.Add(parsed);
        }

        descriptor.Properties["TenantId"] = JsonSerializer.SerializeToElement(
            app.TenantId?.ToString() ?? string.Empty
        );
        descriptor.Properties["Protocol"] = JsonSerializer.SerializeToElement(app.Protocol);
        descriptor.Properties["RequireConsent"] = JsonSerializer.SerializeToElement(
            app.RequireConsent.ToString()
        );
        descriptor.Properties["RequirePkce"] = JsonSerializer.SerializeToElement(
            app.RequirePkce.ToString()
        );
        descriptor.Properties["Description"] = JsonSerializer.SerializeToElement(
            app.Description ?? string.Empty
        );

        return descriptor;
    }
}
