using Core.Application.Authorization;
using Core.Infrastructure.Security;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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
            Identity.Application.Abstractions.IExternalUserSessionService,
            Identity.Application.Services.ExternalUserSessionService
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

        services.AddIdentityFallbackAuthorization();
        services.AddTransient<IStartupFilter, Security.OpenIddictRlsStartupFilter>();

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
                    .SetIntrospectionEndpointUris("/connect/introspect")
                    .SetUserInfoEndpointUris("/connect/userinfo");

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
                    .EnableTokenEndpointPassthrough()
                    .EnableUserInfoEndpointPassthrough();

                if (environment.IsDevelopment())
                {
                    aspNetCoreBuilder.DisableTransportSecurityRequirement();
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
                options.AddEventHandler(Services.OpenIddictAuthorizationValidationHandler.Descriptor);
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
        var oidcSessionTimeoutMinutes =
            configuration.GetValue<int?>("OpenIddict:SessionTimeoutMinutes")
            ?? configuration.GetValue<int?>("Jwt:ExpiryMinutes");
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
}
