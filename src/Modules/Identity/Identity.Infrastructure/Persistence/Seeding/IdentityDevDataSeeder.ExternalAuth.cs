using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Identity.Infrastructure.Services;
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
        IIdEncryptionService idEncryption,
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
                ClientSecretEncrypted = idEncryption.EncryptString("dev-google-sso-client-secret"),
                Scopes = "openid profile email",
                EnabledForOperationalUsers = true,
                EnabledForCustomerAccounts = true,
                IsActive = true,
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
                ClientSecretEncrypted = idEncryption.EncryptString("dev-entra-sso-client-secret"),
                Scopes = "openid profile email",
                EnabledForOperationalUsers = true,
                EnabledForCustomerAccounts = true,
                IsActive = true,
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
                ClientSecretEncrypted = idEncryption.EncryptString("dev-ahly-okta-client-secret"),
                TrustIdpMfa = true,
                Scopes = "openid profile email groups",
                EnabledForOperationalUsers = true,
                EnabledForCustomerAccounts = false,
                IsActive = true,
                ButtonColor = "#D32F2F",
                ButtonLabel = "Sign in with Ahly Corporate ID",
                DisplayOrder = 3,
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "falcon-entra",
                Name = "Desert Falcons Entra ID",
                Protocol = "oidc",
                TenantId = DevSeedConstants.FalconTenantId,
                Authority = "https://login.microsoftonline.com/desertfalcons.onmicrosoft.com/v2.0",
                ClientId = "falcon-dev-entra-client-id",
                ClientSecretEncrypted = idEncryption.EncryptString(
                    "dev-falcon-entra-client-secret"
                ),
                TrustIdpMfa = true,
                Scopes = "openid profile email",
                EnabledForOperationalUsers = true,
                EnabledForCustomerAccounts = true,
                IsActive = true,
                ButtonColor = "#E5A93C",
                ButtonLabel = "Sign in with Falcons SSO",
                DisplayOrder = 4,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "acfc-saml",
                Name = "Arab Contractors SAML 2.0",
                Protocol = "saml",
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SamlIdpEntityId = "https://idp.arabcontractorsfc.com/saml2/metadata",
                SamlSsoUrl = "https://idp.arabcontractorsfc.com/saml2/sso",
                SamlCertificate = CreateDevSamlCertificatePem("CN=Arab Contractors SAML 2.0 IdP"),
                Scopes = null,
                TrustIdpMfa = true,
                EnabledForOperationalUsers = true,
                EnabledForCustomerAccounts = true,
                IsActive = true,
                ButtonColor = "#FACC15",
                ButtonLabel = "Sign in with ACFC SAML ID",
                DisplayOrder = 4,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            },
        };

        foreach (var p in providers)
        {
            var existing = await context
                .IdentityProviders.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.Slug == p.Slug && x.TenantId == p.TenantId, ct);

            if (existing is null)
            {
                await context.IdentityProviders.AddAsync(p, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Seeded IdentityProvider: {Name} ({Slug})", p.Name, p.Slug);
                continue;
            }

            var updated = HealExistingIdentityProvider(existing, p, logger);
            if (updated)
            {
                await context.SaveChangesAsync(ct);
            }
        }
    }

    private static bool HealExistingIdentityProvider(
        IdentityProvider existing,
        IdentityProvider target,
        ILogger logger
    )
    {
        var changed = false;

        if (existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            changed = true;
        }

        if (existing.IsActive != target.IsActive)
        {
            existing.IsActive = target.IsActive;
            changed = true;
        }

        // Heal OIDC rows seeded by older builds with an un-decryptable placeholder secret.
        if (
            !string.IsNullOrEmpty(target.ClientSecretEncrypted)
            && (
                string.IsNullOrEmpty(existing.ClientSecretEncrypted)
                || existing.ClientSecretEncrypted.StartsWith(
                    "dev_encrypted_",
                    StringComparison.Ordinal
                )
            )
        )
        {
            existing.ClientSecretEncrypted = target.ClientSecretEncrypted;
            changed = true;
            logger.LogInformation(
                "Re-encrypted dev client secret for IdentityProvider {Slug}",
                existing.Slug
            );
        }

        // Heal SAML rows missing required Entity ID, SSO URL, or parseable X.509 certificate.
        if (string.Equals(target.Protocol, "saml", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(existing.SamlIdpEntityId))
            {
                existing.SamlIdpEntityId = target.SamlIdpEntityId;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(existing.SamlSsoUrl))
            {
                existing.SamlSsoUrl = target.SamlSsoUrl;
                changed = true;
            }

            if (!SamlCertificateHelper.TryLoadPublicCertificate(existing.SamlCertificate, out _))
            {
                existing.SamlCertificate = target.SamlCertificate;
                changed = true;
            }
        }

        return changed;
    }

    private static string CreateDevSamlCertificatePem(string subjectName)
    {
        using var cert = SecurityCertificateLoader.CreateSelfSigned(subjectName);
        var base64 = Convert.ToBase64String(cert.RawData, Base64FormattingOptions.InsertLineBreaks);
        return $"-----BEGIN CERTIFICATE-----\n{base64}\n-----END CERTIFICATE-----";
    }
}
