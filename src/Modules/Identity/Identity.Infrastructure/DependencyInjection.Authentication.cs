using System.Security.Claims;
using Core.Infrastructure.Security;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;

namespace Identity.Infrastructure;

/// <summary>
/// JWT bearer, cookie, and OpenIddict authentication configuration for the Identity module.
/// </summary>
public static partial class DependencyInjection
{
    private static void AddIdentityAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        // Shared single-use server-side tickets (SSO state/nonce/purpose, passwordless 2FA pending tokens)
        // and the redirect-URI allow-list used by every federated flow.
        services.AddHttpContextAccessor();
        services.AddSingleton<
            Identity.Application.Abstractions.IExternalAuthStateStore,
            Services.ExternalAuthStateStore
        >();
        services.AddSingleton<
            Identity.Application.Abstractions.IExternalAuthHandoffStore,
            Services.ExternalAuthHandoffStore
        >();
        services.AddSingleton<
            Identity.Application.Abstractions.ITwoFactorPendingTicketService,
            Services.TwoFactorPendingTicketService
        >();
        services.AddScoped<
            Identity.Application.Abstractions.IExternalRedirectUriValidator,
            Services.ExternalRedirectUriValidator
        >();
        services.AddScoped<
            Identity.Application.Abstractions.ITenantOriginOwnershipValidator,
            Services.TenantOriginOwnershipValidator
        >();
        services.AddScoped<
            Identity.Application.Abstractions.IExternalAdminSessionService,
            Identity.Application.Services.ExternalAdminSessionService
        >();

        services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            options =>
            {
                options.Events ??= new JwtBearerEvents();
                var previousOnTokenValidated = options.Events.OnTokenValidated;

                options.Events.OnTokenValidated = async context =>
                {
                    await previousOnTokenValidated(context);
                    if (context.Result is not null)
                    {
                        return;
                    }

                    await ValidateAccountStatusAsync(context);
                };
            }
        );

        // OIDC Session Cookie Authentication (used exclusively by /connect/authorize)
        services
            .AddAuthentication()
            .AddCookie(
                "OidcSession",
                options => ConfigureOidcSessionCookie(options, configuration, environment)
            );

        services.AddAuthorization();

        services
            .AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore().UseDbContext<IdentityDbContext>();
            })
            .AddServer(options =>
            {
                options
                    .SetAuthorizationEndpointUris("/connect/authorize")
                    .SetTokenEndpointUris("/connect/token")
                    .SetIntrospectionEndpointUris("/connect/introspect");

                options
                    .AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .AllowClientCredentialsFlow();

                options.RegisterScopes(
                    OpenIddictConstants.Scopes.OpenId,
                    OpenIddictConstants.Scopes.Email,
                    OpenIddictConstants.Scopes.Profile,
                    OpenIddictConstants.Scopes.Roles,
                    OpenIddictConstants.Scopes.OfflineAccess
                );

                options.RequireProofKeyForCodeExchange();

                if (Services.SecurityCertificateLoader.IsDevelopmentLike(environment))
                {
                    options
                        .AddDevelopmentEncryptionCertificate()
                        .AddDevelopmentSigningCertificate();
                }
                else
                {
                    // Fail-closed: ephemeral keys would invalidate every issued token/code on restart
                    // and break multi-instance deployments, so persistent certificates are mandatory.
                    var signingCertificate =
                        Services.SecurityCertificateLoader.TryLoad(
                            configuration,
                            Services.SecurityCertificateLoader.SigningPfxKey,
                            Services.SecurityCertificateLoader.SigningPasswordKey
                        )
                        ?? throw new InvalidOperationException(
                            $"OpenIddict signing certificate is not configured. Set "
                                + $"'{Services.SecurityCertificateLoader.SigningPfxKey}' (Base64 PFX) and "
                                + $"'{Services.SecurityCertificateLoader.SigningPasswordKey}' for the "
                                + $"{environment.EnvironmentName} environment."
                        );
                    var encryptionCertificate =
                        Services.SecurityCertificateLoader.TryLoad(
                            configuration,
                            Services.SecurityCertificateLoader.EncryptionPfxKey,
                            Services.SecurityCertificateLoader.EncryptionPasswordKey,
                            Services.SecurityCertificateLoader.SigningPasswordKey
                        )
                        ?? throw new InvalidOperationException(
                            $"OpenIddict encryption certificate is not configured. Set "
                                + $"'{Services.SecurityCertificateLoader.EncryptionPfxKey}' (Base64 PFX) and "
                                + $"'{Services.SecurityCertificateLoader.EncryptionPasswordKey}' for the "
                                + $"{environment.EnvironmentName} environment."
                        );

                    options.AddSigningCertificate(signingCertificate);
                    options.AddEncryptionCertificate(encryptionCertificate);
                }

                var aspNetCoreBuilder = options
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();

                if (environment.IsDevelopment())
                {
                    aspNetCoreBuilder.DisableTransportSecurityRequirement();
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });
    }

    /// <summary>
    /// Configures the <c>OidcSession</c> authentication cookie options and per-request sign-in /
    /// sign-out cookie security hooks so <c>*.localhost</c> development subdomains retain session
    /// cookies consistently across issuance and eviction.
    /// </summary>
    /// <param name="options">The cookie authentication options instance to configure.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="environment">Current host environment.</param>
    internal static void ConfigureOidcSessionCookie(
        CookieAuthenticationOptions options,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        options.LoginPath = "/oidc/login";
        options.Cookie.Name = configuration["Branding:CookiePrefix"] is string prefix
            ? $"{prefix}.oidc.session"
            : "scr.oidc.session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = environment.IsDevelopment()
            ? SameSiteMode.Lax
            : SameSiteMode.None;
        options.Cookie.SecurePolicy = environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        var oidcSessionTimeoutMinutes = configuration.GetValue<int?>(
            "OpenIddict:SessionTimeoutMinutes"
        ) ?? configuration.GetValue<int?>("Jwt:ExpiryMinutes");
        options.ExpireTimeSpan = TimeSpan.FromMinutes(
            oidcSessionTimeoutMinutes is > 0 ? oidcSessionTimeoutMinutes.Value : 30
        );
        options.Events = new CookieAuthenticationEvents
        {
            OnSigningIn = context =>
            {
                AuthCookiePolicy.ApplyCookieSecurity(
                    context.CookieOptions,
                    context.HttpContext,
                    environment.IsDevelopment(),
                    preserveHttpsSecureInDev: true
                );
                return Task.CompletedTask;
            },
            OnSigningOut = context =>
            {
                AuthCookiePolicy.ApplyCookieSecurity(
                    context.CookieOptions,
                    context.HttpContext,
                    environment.IsDevelopment(),
                    preserveHttpsSecureInDev: true
                );
                return Task.CompletedTask;
            },
        };
    }

    private static async Task ValidateAccountStatusAsync(TokenValidatedContext context)
    {
        try
        {
            var idClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var isAdmin = context.Principal?.FindFirst("admin")?.Value == "true";

            if (string.IsNullOrEmpty(idClaim) || !Guid.TryParse(idClaim, out var id))
            {
                context.Fail("Invalid token: missing or invalid ID claim");
                return;
            }

            using var scope = context.HttpContext.RequestServices.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var ct = context.HttpContext.RequestAborted;

            if (isAdmin)
            {
                var adminActive = await dbContext
                    .Admins.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(a => a.Id == id && !a.IsDeleted)
                    .Select(a =>
                        (bool?)(
                            a.IsActive
                            && (
                                a.TenantId == null
                                || (
                                    a.Tenant != null
                                    && a.Tenant.IsActive
                                    && !a.Tenant.IsSuspended
                                    && !a.Tenant.IsDeleted
                                )
                            )
                        )
                    )
                    .FirstOrDefaultAsync(ct);

                if (adminActive != true)
                {
                    context.Fail(
                        "Admin no longer exists, is inactive, or belongs to an inactive tenant"
                    );
                }
            }
            else
            {
                var userActive = await dbContext
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(u => u.Id == id && !u.IsDeleted)
                    .Select(u =>
                        (bool?)(
                            u.IsActive
                            && u.Tenant != null
                            && u.Tenant.IsActive
                            && !u.Tenant.IsSuspended
                            && !u.Tenant.IsDeleted
                        )
                    )
                    .FirstOrDefaultAsync(ct);

                if (userActive != true)
                {
                    context.Fail(
                        "User no longer exists, is inactive, or belongs to an inactive tenant"
                    );
                }
            }
        }
        catch (OperationCanceledException)
        {
            context.Fail("Request cancelled");
        }
    }
}
