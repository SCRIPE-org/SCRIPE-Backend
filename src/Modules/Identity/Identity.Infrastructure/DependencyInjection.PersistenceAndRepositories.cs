using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Queries;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Identity.Infrastructure.Providers;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure;

/// <summary>
/// DbContext provider registration, repositories, and seeding service wiring for the Identity module.
/// </summary>
public static partial class DependencyInjection
{
    private static void AddIdentityPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddModuleMultiProviderDatabase<
            IdentityDbContext,
            SqlServerIdentityDbContext,
            OracleIdentityDbContext,
            PostgreSqlIdentityDbContext
        >(configuration, "Identity");

        services.AddOutboxProcessing<IdentityDbContext>();
        services.AddModuleReceiptContext<IdentityDbContext>("Identity");

        services.AddScoped<IIdentityUnitOfWork, IdentityUnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => new UnitOfWork(
            sp.GetRequiredService<IdentityDbContext>()
        ));

        services.AddScoped<IAuditDbContext>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<
            IAuditLogRepository,
            Core.Infrastructure.Persistence.Repositories.AuditLogRepository
        >();

        services.AddScoped<INotificationDbContext>(sp =>
            sp.GetRequiredService<IdentityDbContext>()
        );
        services.AddScoped<
            INotificationRepository,
            Core.Infrastructure.Persistence.Repositories.NotificationRepository
        >();
        services.AddScoped<
            INotificationPreferenceRepository,
            Core.Infrastructure.Persistence.Repositories.NotificationPreferenceRepository
        >();
    }

    private static void AddIdentityRepositories(this IServiceCollection services)
    {
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<ICustomerAccountRepository, CustomerAccountRepository>();
        services.AddScoped<IPermissionListProjectionQuery, PermissionListProjectionQuery>();

        // Cross-module read contracts (D-12/D-25): mandatory, no permissive no-op default.
        services.AddScoped<IAdminReader, AdminReader>();
        services.AddScoped<ICustomerAccountReader, CustomerAccountReader>();
        services.AddScoped<IAdminSovereignContextContract, AdminSovereignContextContractService>();

        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantDomainRepository, TenantDomainRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IPasswordHistoryRepository, PasswordHistoryRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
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
        services.AddScoped<
            IRoleWorkspaceEntryPolicyRepository,
            RoleWorkspaceEntryPolicyRepository
        >();
        services.AddScoped<
            IAdminWorkspaceEntryPreferenceRepository,
            AdminWorkspaceEntryPreferenceRepository
        >();

        // Auth Redesign: Passkey / QR Login / WebAuthn
        services.AddScoped<IAdminPasskeyRepository, AdminPasskeyRepository>();
        services.AddScoped<IWebAuthnChallengeRepository, WebAuthnChallengeRepository>();
        services.AddScoped<IQrLoginSessionRepository, QrLoginSessionRepository>();

        // Self-Service Signup Sessions
        services.AddScoped<ISignupSessionRepository, SignupSessionRepository>();

        // Identity Context Extensions & Sovereign Account entities
        services.AddScoped<ITenantMembershipRepository, TenantMembershipRepository>();
        services.AddScoped<IScopeGrantRepository, ScopeGrantRepository>();
        services.AddScoped<IOperationalScopeGrantRepository, OperationalScopeGrantRepository>();
        services.AddScoped<IDeviceRegistrationRepository, DeviceRegistrationRepository>();
        services.AddScoped<ISovereignAccountRepository, SovereignAccountRepository>();

        // Unified Identity System repositories
        services.AddScoped<IExternalLoginRepository, ExternalLoginRepository>();
        services.AddScoped<IIdentityProviderRepository, IdentityProviderRepository>();
        services.AddScoped<IOAuthApplicationRepository, OAuthApplicationRepository>();
    }

    private static void AddIdentityProvidersAndSeeders(this IServiceCollection services)
    {
        services.AddSingleton<IModulePermissionProvider, IdentityPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, IdentityMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, IdentityFeatureProvider>();

        services.AddSingleton<DatabaseSeeder>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<DatabaseSeeder>());
        services.AddScoped<IModuleDevDataSeeder, IdentityDevDataSeeder>();

        services.AddScoped<
            Core.Application.DataExchange.IEntityDataExchangeProvider,
            AdminDataExchangeProvider
        >();
        services.AddScoped<
            Core.Application.DataExchange.IEntityDataExchangeProvider,
            CustomerAccountDataExchangeProvider
        >();
        services.AddScoped<
            Core.Application.Documents.IReportDatasetProvider,
            Identity.Infrastructure.Reporting.IdentityAuditReportDatasetProvider
        >();
    }
}
