using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development OIDC/SAML identity provider and OAuth application seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedIdentityProvidersAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var providers = new[]
        {
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "google",
                Name = "Google Workspace SSO",
                Protocol = "oidc",
                TenantId = null,
                Authority = "https://accounts.google.com",
                ClientId = "scripe-dev-google-sso.apps.googleusercontent.com",
                ClientSecretEncrypted = "dev_encrypted_gsuite_secret_dummy",
                Scopes = "openid profile email",
                EnabledForAdmins = true,
                EnabledForUsers = true,
                ButtonColor = "#4285F4",
                ButtonLabel = "Sign in with Google",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "microsoft",
                Name = "Microsoft Entra ID",
                Protocol = "oidc",
                TenantId = null,
                Authority = "https://login.microsoftonline.com/common/v2.0",
                ClientId = "scripe-dev-azure-ad-client-id",
                ClientSecretEncrypted = "dev_encrypted_azure_ad_secret_dummy",
                Scopes = "openid profile email",
                EnabledForAdmins = true,
                EnabledForUsers = true,
                ButtonColor = "#00A4EF",
                ButtonLabel = "Sign in with Microsoft",
                DisplayOrder = 2,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "ahly-okta",
                Name = "Al Ahly SC Enterprise SSO",
                Protocol = "oidc",
                TenantId = DevSeedConstants.AhlyTenantId,
                Authority = "https://ahlyclub.okta.com/oauth2/default",
                ClientId = "ahly-prod-okta-client-id",
                ClientSecretEncrypted = "dev_encrypted_okta_secret_dummy",
                Scopes = "openid profile email groups",
                EnabledForAdmins = true,
                EnabledForUsers = false,
                ButtonColor = "#D32F2F",
                ButtonLabel = "Sign in with Ahly Corporate ID",
                DisplayOrder = 3,
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
        };

        foreach (var p in providers)
        {
            if (
                !await context
                    .IdentityProviders.IgnoreQueryFilters()
                    .AnyAsync(x => x.Slug == p.Slug && x.TenantId == p.TenantId, ct)
            )
            {
                await context.IdentityProviders.AddAsync(p, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Seeded IdentityProvider: {Name} ({Slug})", p.Name, p.Slug);
            }
        }
    }

    private static async Task SeedOAuthApplicationsAsync(
        IdentityDbContext context,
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
                ClientSecretHash = "dummy_bcrypt_hash_for_gate_sdk",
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
            if (
                !await context
                    .OAuthApplications.IgnoreQueryFilters()
                    .AnyAsync(x => x.ClientId == app.ClientId && x.TenantId == app.TenantId, ct)
            )
            {
                await context.OAuthApplications.AddAsync(app, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation(
                    "Seeded OAuthApplication: {DisplayName} ({ClientId})",
                    app.DisplayName,
                    app.ClientId
                );
            }
        }
    }
}
