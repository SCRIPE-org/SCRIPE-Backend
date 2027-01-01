using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Identity.Infrastructure.BackgroundJobs;
using Identity.Infrastructure.Compliance;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Domain services, SSRF-guarded webhook HTTP clients, and background job registrations for the Identity module.
/// </summary>
public static partial class DependencyInjection
{
    internal static void AddIdentityServicesAndJobs(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddIdentityWebhooks();
        services.AddIdpConnectionProbe(configuration);
        services.AddIdentityRuntimeSecurity();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<CentralFederationOptions>(
            configuration.GetSection(CentralFederationOptions.SectionName)
        );
        services.AddSingleton<IJwtService, JwtService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        services
            .AddOptions<VerificationSettings>()
            .Bind(configuration.GetSection(VerificationSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.Configure<ExternalAuthSettings>(
            configuration.GetSection(ExternalAuthSettings.SectionName)
        );

        services.AddScoped<IOtpService, OtpService>();
        services.AddSingleton<ITfaService, TfaService>();
        services.Configure<WebAuthnOptions>(configuration.GetSection(WebAuthnOptions.SectionName));
        services.AddScoped<IWebAuthnService, Fido2PasskeyService>();
        services.AddScoped<ISudoService, SudoService>();
        services.AddScoped<ITenantUrlResolver, TenantUrlResolver>();
        services.AddScoped<IVerifiedOriginEvaluator, VerifiedOriginEvaluator>();
        services.AddScoped<IAuthOriginPolicyEvaluator, AuthOriginPolicyEvaluator>();
        services.AddScoped<ITenantOriginOwnershipValidator, TenantOriginOwnershipValidator>();

        services.AddHttpClient<IExternalAuthService, ExternalAuthService>();
        services
            .AddHttpClient<IOidcClientService, OidcClientService>()
            .ConfigurePrimaryHttpMessageHandler(CreateSsrfSafeHandler);
        services.AddHttpClient<IDnsVerificationService, DnsVerificationService>();
        services.AddScoped<ISamlClientService, SamlClientService>();
        services.AddScoped<ISamlServerService, SamlServerService>();

        services.AddScoped<ITenantHierarchyService, TenantHierarchyService>();
        services.AddScoped<IScopeGrantResolver, ScopeGrantResolver>();
        services.AddScoped<IOperationalScopeAccessResolver, OperationalScopeAccessResolver>();
        services.AddScoped<ITenantContextGrantVerifier, TenantContextGrantVerifier>();
        services.AddScoped<ITenantMembershipContextResolver, TenantMembershipContextResolver>();

        services.AddScoped<ITenantPasswordValidator, TenantPasswordValidator>();
        services.AddScoped<ISecurityPolicyService, SecurityPolicyService>();
        services.AddScoped<IPasswordMutationService, PasswordMutationService>();
        services.AddScoped<ISignupTenantScope, SignupTenantScope>();
        services.AddScoped<ISessionIssuerService, SessionIssuerService>();
        services.AddScoped<IPlatformHealthService, PlatformHealthService>();
        services.AddScoped<ITenantQuotaService, TenantQuotaService>();

        // Cross-module entitlement & resolution services
        services.AddScoped<IPermissionReader, PermissionReader>();
        services.AddScoped<ITenantPermissionManager, TenantPermissionManager>();
        services.AddScoped<IActivePersonalTokenCountReader, ActivePersonalTokenCountReader>();
        services.AddScoped<ITenantResourceCountProvider, TenantResourceCountProvider>();
        services.AddScoped<ITenantUserEmailResolver, TenantUserEmailResolver>();
        services.AddScoped<ITenantInfoResolver, TenantInfoResolver>();
        services.AddScoped<ITenantActivityResolver, TenantActivityResolver>();
        services.AddScoped<ICustomerAccountInfoResolver, CustomerAccountInfoResolver>();
        services.AddScoped<IUserInfoResolver, UserInfoResolver>();
        services.AddScoped<IOverflowResourceDeactivator, OverflowResourceDeactivator>();
        services.AddScoped<ITenantProvisioner, TenantProvisioner>();

        services.AddScoped<IUserSecurityService, UserSecurityService>();
        services.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
        services.AddSingleton<IUserPermissionCache, UserPermissionCache>();
        services.AddSingleton<IAccountRevocationCache, AccountRevocationCache>();
        services.AddScoped<ITenantGuardianService, TenantGuardianService>();

        services.AddIdentityBackgroundJobs();

        services.AddScoped<IUserDataProvider, IdentityUserDataProvider>();
        services.AddScoped<IUserDataAnonymizer, IdentityUserDataAnonymizer>();
        services.AddScoped<IUserDataRestrictor, IdentityUserDataRestrictor>();
    }

    internal static void AddIdentityWebhooks(this IServiceCollection services)
    {
        services.Configure<Core.Infrastructure.Services.WebhookDispatchOptions>(opts =>
            opts.DeferCommandDeliveryToBackground = true
        );
        services.AddScoped<IWebhookDeliveryEngine, WebhookDeliveryEngine>();
        services.AddScoped<IWebhookService, WebhookService>();
        services
            .AddHttpClient(
                "WebhookDelivery",
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("Accept", "application/json");
                }
            )
            .ConfigurePrimaryHttpMessageHandler(() =>
                SsrfSafeHttpClientHandlerFactory.Create(
                    pooledConnectionLifetime: TimeSpan.FromMinutes(5),
                    allowPrivateNetworks: false
                )
            );
    }

    private static void AddIdentityBackgroundJobs(this IServiceCollection services)
    {
        services.AddAutoJob<EmailProcessingJob>();
        services.AddAutoJob<WebhookRetryJob>();
        services.AddAutoJob<WebhookLogCleanupJob>();
        services.AddAutoJob<IdentitySoftDeleteCleanupJob>();
        services.AddAutoJob<AuthSessionCleanupJob>();
        services.AddAutoJob<AuditArchivalJob>();
        services.AddAutoJob<SignupSessionCleanupJob>();
        services.AddAutoJob<PendingSignupReaperJob>();
        services.AddAutoJob<TenantDomainRevalidationJob>();
    }

    private static void AddAutoJob<TJob>(this IServiceCollection services)
        where TJob : class, IAutoRegisteredJob
    {
        services.AddScoped<TJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<TJob>());
    }
}
