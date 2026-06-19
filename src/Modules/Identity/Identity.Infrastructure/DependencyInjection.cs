using System.Security.Claims;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Identity.Application;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Identity.Infrastructure.Providers;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;

namespace Identity.Infrastructure;

/// <summary>
/// Identity module dependency injection registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Identity module services
    /// </summary>
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        // NOTE: Core infrastructure (ICurrentUser, Audit, Cache, etc.) is registered
        // independently in Program.cs via AddCoreInfrastructure() — not here.
        // This ensures all containers (not just Identity) get core services.

        // Register Identity Application services (mapping rules)
        // Webhook event catalog is registered post-build via InitializeIdentityWebhookEvents()
        services.AddIdentityApplication();

        // Register DbContext using flexible database configuration
        // Uses module-specific config (Database.Modules.Identity) with fallback to shared config
        services.AddModuleMultiProviderDatabase<
            IdentityDbContext,
            SqlServerIdentityDbContext,
            OracleIdentityDbContext,
            PostgreSqlIdentityDbContext
        >(configuration, "Identity");

        // Register Identity context in the outbox processing registry
        services.AddOutboxProcessing<IdentityDbContext>();

        // Register UnitOfWork for Identity context
        services.AddScoped<IIdentityUnitOfWork, IdentityUnitOfWork>();

        // Register default IUnitOfWork for Core components (Webhooks, Email, etc.)
        // This is safe now because Entitlements uses IEntitlementsUnitOfWork and does not overwrite this.
        services.AddScoped<Core.Domain.Abstractions.IUnitOfWork>(sp => new UnitOfWork(
            sp.GetRequiredService<IdentityDbContext>()
        ));

        // Register repositories
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantDomainRepository, TenantDomainRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();
        services.AddScoped<IWorkspaceRepository, WorkspaceRepository>();
        services.AddScoped<IRoleMenuItemRepository, RoleMenuItemRepository>();
        services.AddScoped<ITenantPermissionRepository, TenantPermissionRepository>();
        services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
        services.AddScoped<IRecycleBinRepository, RecycleBinRepository>();
        services.AddScoped<ITenantMenuOverrideRepository, TenantMenuOverrideRepository>();
        services.AddScoped<IUserGroupRepository, UserGroupRepository>();
        services.AddScoped<ICustomizationRepository, CustomizationRepository>();
        services.AddScoped<ILoginThemeRepository, LoginThemeRepository>();
        services.AddScoped<IAdminWorkspacePinRepository, AdminWorkspacePinRepository>();

        // Auth Redesign: Passkey / QR Login / WebAuthn
        services.AddScoped<IAdminPasskeyRepository, AdminPasskeyRepository>();
        services.AddScoped<IWebAuthnChallengeRepository, WebAuthnChallengeRepository>();
        services.AddScoped<IQrLoginSessionRepository, QrLoginSessionRepository>();

        // Self-Service Signup Sessions (Phase 3)
        services.AddScoped<ISignupSessionRepository, SignupSessionRepository>();


        // Messaging & Communication Center (Phase 10)
        services.AddScoped<IMessageTemplateRepository, MessageTemplateRepository>();
        services.AddScoped<ISentEmailLogRepository, SentEmailLogRepository>();
        services.AddScoped<ITemplateRenderer, TemplateRenderer>();
        services.AddScoped<EmailJobProcessor>();

        // Webhook System (Phase 10.5 — Persistent Retry Architecture)
        services.AddScoped<IWebhookRepository, WebhookRepository>();
        services.AddScoped<IWebhookDeliveryEngine, Core.Infrastructure.Services.WebhookDeliveryEngine>();
        services.AddScoped<IWebhookService, Core.Infrastructure.Services.WebhookService>();
        services.AddHttpClient(
            "WebhookDelivery",
            client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            }
        ).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            // HIGH-01 fix: Connect-time SSRF validation prevents DNS rebinding TOCTOU attacks.
            // Resolves DNS at connect time and blocks connections to private/reserved IPs.
            ConnectCallback = async (context, ct) =>
            {
                var addresses = await System.Net.Dns.GetHostAddressesAsync(
                    context.DnsEndPoint.Host, ct);

                foreach (var addr in addresses)
                {
                    if (Core.Infrastructure.Services.WebhookDeliveryEngine.IsPrivateOrReservedIp(addr))
                        throw new InvalidOperationException(
                            $"SSRF blocked: connection to private IP {addr} via {context.DnsEndPoint.Host}");
                }

                if (addresses.Length == 0)
                    throw new InvalidOperationException(
                        $"SSRF blocked: no valid addresses for {context.DnsEndPoint.Host}");

                var socket = new System.Net.Sockets.Socket(
                    System.Net.Sockets.SocketType.Stream,
                    System.Net.Sockets.ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(addresses[0], context.DnsEndPoint.Port, ct);
                    return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        });

        // Unified Identity System repositories
        services.AddScoped<IExternalLoginRepository, ExternalLoginRepository>();
        services.AddScoped<IIdentityProviderRepository, IdentityProviderRepository>();
        services.AddScoped<IOAuthApplicationRepository, OAuthApplicationRepository>();

        // Register IAuditDbContext for audit logging
        services.AddScoped<IAuditDbContext>(sp => sp.GetRequiredService<IdentityDbContext>());


        // Register AuditLogRepository (depends on IAuditDbContext above)
        // This is registered here (not in Core DI) because IAuditDbContext is Identity-specific
        services.AddScoped<
            IAuditLogRepository,
            Core.Infrastructure.Persistence.Repositories.AuditLogRepository
        >();

        // Register INotificationDbContext for notification storage
        services.AddScoped<INotificationDbContext>(sp =>
            sp.GetRequiredService<IdentityDbContext>()
        );

        // Register Notification Repositories (in Core.Infrastructure — shared across modules)
        services.AddScoped<
            INotificationRepository,
            Core.Infrastructure.Persistence.Repositories.NotificationRepository
        >();
        services.AddScoped<
            INotificationPreferenceRepository,
            Core.Infrastructure.Persistence.Repositories.NotificationPreferenceRepository
        >();

        // Register core services
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<Identity.Application.Options.SecurityOptions>(
            configuration.GetSection(Identity.Application.Options.SecurityOptions.SectionName)
        );
        services.AddSingleton<IJwtService, JwtService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        // Register new verification settings
        services.Configure<VerificationSettings>(
            configuration.GetSection(VerificationSettings.SectionName)
        );
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.Configure<SmsSettings>(configuration.GetSection(SmsSettings.SectionName));
        services.Configure<ExternalAuthSettings>(
            configuration.GetSection(ExternalAuthSettings.SectionName)
        );

        // Register OTP service
        services.AddScoped<IOtpService, OtpService>();

        // Register 2FA/TFA service
        services.AddSingleton<ITfaService, TfaService>();

        // Register WebAuthn/FIDO2 service
        services.Configure<WebAuthnOptions>(configuration.GetSection(WebAuthnOptions.SectionName));
        services.AddScoped<IWebAuthnService, Fido2WebAuthnService>();

        // Register Email service (Dev or Prod based on config)
        var emailMode = configuration[$"{EmailSettings.SectionName}:Mode"] ?? "Dev";
        if (emailMode.Equals("Prod", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, DevEmailSender>();
        }

        // Register Tenant URL Resolver (subdomain-aware URL generation for emails)
        // Must be in Identity.Infrastructure because it depends on ITenantDomainRepository
        services.AddScoped<ITenantUrlResolver, TenantUrlResolver>();

        // Register SMS service (Dev or Prod based on config)
        var smsMode = configuration[$"{SmsSettings.SectionName}:Mode"] ?? "Dev";
        if (smsMode.Equals("Prod", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<ISmsSender, TwilioSmsSender>();
        }
        else
        {
            services.AddScoped<ISmsSender, DevSmsSender>();
        }

        // Register External Auth service
        services.AddHttpClient<IExternalAuthService, ExternalAuthService>();

        // Register OIDC Client service for SSO (Unified Identity System)
        services.AddHttpClient<IOidcClientService, OidcClientService>();

        // Register SAML Client service
        services.AddScoped<ISamlClientService, SamlClientService>();

        // Register SAML Server service (IdP)
        services.AddScoped<ISamlServerService, SamlServerService>();

        // Register tenant hierarchy service for permission checking
        services.AddScoped<
            Core.Application.Abstractions.ITenantHierarchyService,
            TenantHierarchyService
        >();

        // Register tenant settings enforcement services
        services.AddScoped<ITenantPasswordValidator, TenantPasswordValidator>();
        services.AddScoped<ITenantQuotaService, TenantQuotaService>();

        // Cross-module permission services (used by Entitlements for edition-based permission sync)
        services.AddScoped<IPermissionReader, PermissionReader>();
        services.AddScoped<ITenantPermissionManager, TenantPermissionManager>();

        // Cross-module resource counting (used by Entitlements for trial snapshots)
        services.AddScoped<ITenantResourceCountProvider, TenantResourceCountProvider>();

        // Cross-module tenant admin email resolution (used by Entitlements for trial/dunning notifications)
        services.AddScoped<ITenantAdminEmailResolver, TenantAdminEmailResolver>();

        // Cross-module tenant info resolution (used by Entitlements billing/invoicing for tenant name/code)
        services.AddScoped<ITenantInfoResolver, TenantInfoResolver>();

        // Cross-module tenant activity resolution (used by Entitlements analytics for login/usage metrics)
        services.AddScoped<ITenantActivityResolver, TenantActivityResolver>();

        // Cross-module user info resolution (used by Entitlements for subscription list/detail user display names)
        services.AddScoped<IUserInfoResolver, UserInfoResolver>();
        services.AddScoped<IAdminInfoResolver, AdminInfoResolver>();

        // Cross-module overflow deactivation (used by Entitlements for edition downgrade overflow policies)
        services.AddScoped<IOverflowResourceDeactivator, OverflowResourceDeactivator>();

        // Cross-module tenant provisioning (used by Entitlements ConvertLeadToTenantCommandHandler)
        // ITenantProvisioner dispatches CreateTenantCommand via ISender — no direct Assembly reference.
        services.AddScoped<ITenantProvisioner, TenantProvisioner>();

        // Register admin security service for token generation
        services.AddScoped<IAdminSecurityService, AdminSecurityService>();

        // Register server-side permission cache (singleton — persists across scoped requests)
        // IMemoryCache is registered by AddMemoryCache() in the host
        services.AddMemoryCache();
        services.AddSingleton<IAdminPermissionCache, AdminPermissionCache>();

        // Register tenant guardian service for protection rules
        services.AddScoped<ITenantGuardianService, TenantGuardianService>();

        // Register Identity-backed recurring jobs. These live with Identity because
        // their repositories and Core IUnitOfWork binding are provided by this module.
        services.AddScoped<EmailProcessingJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<EmailProcessingJob>());
        services.AddScoped<WebhookRetryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<WebhookRetryJob>());
        services.AddScoped<WebhookLogCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<WebhookLogCleanupJob>());

        services.AddScoped<IdentitySoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<IdentitySoftDeleteCleanupJob>());

        services.AddScoped<AuthSessionCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<AuthSessionCleanupJob>());

        // Self-Service Signup Session jobs (Phase 3)
        services.AddScoped<SignupSessionCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<SignupSessionCleanupJob>());
        services.AddScoped<PendingSignupReaperJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<PendingSignupReaperJob>());


        // ── Compliance: Cross-module DSR providers (Phase 14) ───────────────────────
        // Registered as IEnumerable<T> — Compliance DsrExecutionJob resolves all providers.
        // New modules implementing these interfaces just register here.
        services.AddScoped<Core.Application.Abstractions.Compliance.IUserDataProvider,
            Identity.Infrastructure.Compliance.IdentityUserDataProvider>();
        services.AddScoped<Core.Application.Abstractions.Compliance.IUserDataAnonymizer,
            Identity.Infrastructure.Compliance.IdentityUserDataAnonymizer>();
        services.AddScoped<Core.Application.Abstractions.Compliance.IUserDataRestrictor,
            Identity.Infrastructure.Compliance.IdentityUserDataRestrictor>();

        // Register Demo Data Seeder (realistic multi-tenant demo environment)
        services.AddScoped<Services.DemoDataSeeder>();

        // Configure JWT Authentication
        var jwtSecret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(jwtSecret))
        {
            jwtSecret = "change-this-to-a-secure-secret-key-min-32-chars";
        }
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"] ?? configuration["Branding:PlatformName"] ?? "SCRIPE",
                    ValidAudience = configuration["Jwt:Audience"] ?? configuration["Branding:PlatformName"] ?? "SCRIPE",
                    IssuerSigningKey = key,
                    ClockSkew = TimeSpan.Zero,
                };

                // Validate that the user still exists in the database
                // This prevents old JWT tokens from working after user is deleted or DB is reset
                options.Events = new JwtBearerEvents
                {
                    // SignalR JWT support: WebSockets cannot send HTTP headers,
                    // so the token is passed via query string during negotiation.
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;

                        // Only extract from query string for hub endpoints
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },

                    OnTokenValidated = async context =>
                    {
                        try
                        {
                            // Get the user/admin ID from the standard claim
                            var idClaim = context
                                .Principal?.FindFirst(ClaimTypes.NameIdentifier)
                                ?.Value;
                            var isAdmin = context.Principal?.FindFirst("admin")?.Value == "true";

                            if (
                                string.IsNullOrEmpty(idClaim) || !Guid.TryParse(idClaim, out var id)
                            )
                            {
                                context.Fail("Invalid token: missing or invalid ID claim");
                                return;
                            }

                            using var scope = context.HttpContext.RequestServices.CreateScope();

                            var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

                            if (isAdmin)
                            {
                                // Check if admin exists (bypassing global query filters because tenantId is not resolved in HttpContext yet)
                                var admin = await dbContext.Admins
                                    .IgnoreQueryFilters()
                                    .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, context.HttpContext.RequestAborted);

                                if (admin == null || !admin.IsActive)
                                {
                                    context.Fail("Admin no longer exists or is inactive");
                                    return;
                                }
                            }
                            else
                            {
                                // Check if user exists (bypassing global query filters)
                                var user = await dbContext.Users
                                    .IgnoreQueryFilters()
                                    .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, context.HttpContext.RequestAborted);

                                if (user == null || !user.IsActive)
                                {
                                    context.Fail("User no longer exists or is inactive");
                                    return;
                                }
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            // Request was cancelled (user navigated away) - this is normal, just mark as failed silently
                            context.Fail("Request cancelled");
                        }
                    },
                };
            });

        // ─── OIDC Session Cookie Authentication ───────────────────
        // Used exclusively by the /connect/authorize endpoint for OpenIddict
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

        // ─── OpenIddict (OIDC Server) ───────────────────────────
        services
            .AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore().UseDbContext<Persistence.IdentityDbContext>();
            })
            .AddServer(options =>
            {
                // Enable standard OIDC endpoints
                options
                    .SetAuthorizationEndpointUris("/connect/authorize")
                    .SetTokenEndpointUris("/connect/token")
                    .SetIntrospectionEndpointUris("/connect/introspect");

                // Enable Auth Code + PKCE + Refresh Token + Client Credentials flows
                options
                    .AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .AllowClientCredentialsFlow();

                // Register standard scopes supported by the server
                options.RegisterScopes(
                    OpenIddictConstants.Scopes.OpenId,
                    OpenIddictConstants.Scopes.Email,
                    OpenIddictConstants.Scopes.Profile,
                    OpenIddictConstants.Scopes.Roles,
                    OpenIddictConstants.Scopes.OfflineAccess
                );

                // Require PKCE for all auth code flows (security best practice)
                options.RequireProofKeyForCodeExchange();

                // Register signing + encryption credentials
                if (environment.IsDevelopment())
                {
                    options
                        .AddDevelopmentEncryptionCertificate()
                        .AddDevelopmentSigningCertificate();
                }
                else
                {
                    // Production: OpenIddict 7.x REQUIRES at least one asymmetric signing key
                    // for OIDC token operations (ID tokens, authorization codes, etc.).
                    //
                    // Strategy for single-instance deployment (Render):
                    //   - Use ephemeral RSA keys for OpenIddict OIDC tokens
                    //   - OIDC tokens are short-lived (access: 30min, auth code: 5min)
                    //   - Key rotation on restart is acceptable (users re-authenticate)
                    //   - Regular JWT auth uses symmetric HMAC key (configured separately above)
                    //
                    // For multi-replica production (Kubernetes, etc.), replace with:
                    //   options.AddSigningCertificate(certificate)
                    //   options.AddEncryptionCertificate(certificate)
                    //
                    // Security: RSA 2048 = NIST SP 800-57 compliant (~112-bit security)
                    options
                        .AddEphemeralSigningKey()      // RSA 2048 — new key per app start
                        .AddEphemeralEncryptionKey();   // RSA 2048 — new key per app start
                }

                var aspNetCoreBuilder = options
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();

                if (environment.IsDevelopment())
                {
                    // Allow HTTP in development (disable HTTPS requirement)
                    // Without this, OpenIddict rejects all HTTP requests with error ID2085
                    aspNetCoreBuilder.DisableTransportSecurityRequirement();
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });

        // Note: mapping rules are registered in Identity.Application.AddIdentityApplication()

        // ── Module Provider Registrations (Workspace Architecture) ─────────────
        // Each provider is registered as Singleton (stateless, definition-only).
        // The DatabaseSeeder discovers them via GetServices<IModulePermissionProvider>()
        // and GetServices<IModuleMenuProvider>() at startup.
        services.AddSingleton<IModulePermissionProvider, IdentityPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, IdentityMenuProvider>();

        // Register Identity feature provider — owns Identity.* and Tenancy.* features
        services.AddSingleton<IModuleFeatureProvider, IdentityFeatureProvider>();

        // Register mock module feature providers (dev/testing) — discovered by FeatureSeeder
        services.AddSingleton<IModuleFeatureProvider, MockCrmFeatureProvider>();
        services.AddSingleton<IModuleFeatureProvider, MockHrmsFeatureProvider>();
        services.AddSingleton<IModuleFeatureProvider, MockInventoryFeatureProvider>();
        services.AddSingleton<IModuleFeatureProvider, MockAccountingFeatureProvider>();
        services.AddSingleton<IModuleFeatureProvider, MockPayrollFeatureProvider>();
        services.AddSingleton<IModuleFeatureProvider, MockMarketingFeatureProvider>();

        // Register mock providers for testing App Launcher workspaces and permissions
        services.AddSingleton<IModuleMenuProvider, MockCrmMenuProvider>();
        services.AddSingleton<IModuleMenuProvider, MockHrmsMenuProvider>();
        services.AddSingleton<IModuleMenuProvider, MockInventoryMenuProvider>();
        services.AddSingleton<IModuleMenuProvider, MockAccountingMenuProvider>();
        services.AddSingleton<IModuleMenuProvider, MockPayrollMenuProvider>();

        // Register mock permission providers — discovered by PermissionSeeder at startup
        // to populate permission assignment UI for all mock modules
        services.AddSingleton<IModulePermissionProvider, MockCrmPermissionProvider>();
        services.AddSingleton<IModulePermissionProvider, MockHrmsPermissionProvider>();
        services.AddSingleton<IModulePermissionProvider, MockInventoryPermissionProvider>();
        services.AddSingleton<IModulePermissionProvider, MockAccountingPermissionProvider>();
        services.AddSingleton<IModulePermissionProvider, MockPayrollPermissionProvider>();

        // Register Database Seeder (runs on startup)
        services.AddHostedService<DatabaseSeeder>();



        return services;
    }
}

