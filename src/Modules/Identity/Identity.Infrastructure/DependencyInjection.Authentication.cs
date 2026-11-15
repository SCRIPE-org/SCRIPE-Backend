using System.Security.Claims;
using Identity.Infrastructure.Persistence;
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
                options =>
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
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                }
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

                if (environment.IsDevelopment())
                {
                    options
                        .AddDevelopmentEncryptionCertificate()
                        .AddDevelopmentSigningCertificate();
                }
                else
                {
                    options
                        .AddEphemeralSigningKey()
                        .AddEphemeralEncryptionKey();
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
                    .Select(a => (bool?)a.IsActive)
                    .FirstOrDefaultAsync(ct);

                if (adminActive != true)
                {
                    context.Fail("Admin no longer exists or is inactive");
                }
            }
            else
            {
                var userActive = await dbContext
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(u => u.Id == id && !u.IsDeleted)
                    .Select(u => (bool?)u.IsActive)
                    .FirstOrDefaultAsync(ct);

                if (userActive != true)
                {
                    context.Fail("User no longer exists or is inactive");
                }
            }
        }
        catch (OperationCanceledException)
        {
            context.Fail("Request cancelled");
        }
    }
}
