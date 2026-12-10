using Academy.Infrastructure.Persistence;
using Analytics.Infrastructure.Persistence;
using API.IntegrationTests.RowLevelSecurity;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using CRM.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence;
using Media.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence;
using TestCommon.Authorization;
using Testcontainers.PostgreSql;
using Venue.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence;

namespace API.IntegrationTests;

/// <summary>
/// Custom WebApplicationFactory that uses a disposable PostgreSQL container by default or an
/// explicitly supplied loopback scratch database for local integration testing.
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ConnectionVariable = "SCRIPE_API_TEST_POSTGRESQL";
    public const string MigrationConnectionVariable = "SCRIPE_API_TEST_MIGRATION_POSTGRESQL";
    private const string ApprovedDatabasePrefix = "SCRIPE_SHARED_SF_API_";

    private readonly string? _externalConnectionString = Environment.GetEnvironmentVariable(
        ConnectionVariable
    );
    private readonly string? _externalMigrationConnectionString =
        Environment.GetEnvironmentVariable(MigrationConnectionVariable);
    private PostgreSqlContainer? _dbContainer;
    private bool _containerStarted;

    public TestWebApplicationFactory()
    {
        // API startup validates production credentials before WebApplicationFactory applies its
        // Testing environment. Force the test runner's prefixed configuration to use the local
        // no-send email adapter and disable asynchronous jobs before the host is constructed.
        Environment.SetEnvironmentVariable("SCRIPE_Email__Mode", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_Email__Provider", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_BackgroundJobs__Enabled", "false");
        Environment.SetEnvironmentVariable("SCRIPE_SeedDatabase__Enabled", "false");
        Environment.SetEnvironmentVariable(
            "SCRIPE_SeedDatabase__SuperAdminInitialPassword",
            "IntegrationTest!2026"
        );
        Environment.SetEnvironmentVariable(
            "SCRIPE_SeedDatabase__ScripeTenantAdminInitialPassword",
            "IntegrationTest!2026"
        );
        Environment.SetEnvironmentVariable(
            "SCRIPE_Security__InternalApiKey",
            "integration-test-internal-api-key-0123456789abcdef"
        );
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_Cors__AllowedOrigins__0")
            )
        )
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_Cors__AllowedOrigins__0",
                "http://localhost:3000"
            );
        }
    }

    public string ConnectionString => EffectiveConnectionString;

    public string MigrationConnectionString => EffectiveMigrationConnectionString;

    public bool UsesDualRoleRls => EffectiveUsesDualRoleRls;

    protected virtual string EffectiveConnectionString =>
        _externalConnectionString ?? _dbContainer!.GetConnectionString();

    protected virtual string EffectiveMigrationConnectionString =>
        !string.IsNullOrWhiteSpace(_externalMigrationConnectionString)
            ? _externalMigrationConnectionString!
            : EffectiveConnectionString;

    protected virtual bool EffectiveUsesDualRoleRls =>
        !string.IsNullOrWhiteSpace(_externalMigrationConnectionString);

    protected virtual bool ShouldStartDefaultContainer =>
        string.IsNullOrWhiteSpace(_externalConnectionString);

    protected virtual bool EnableRetryOnFailure => false;

    protected virtual bool EnableBackgroundJobs => false;

    protected virtual bool SeedDatabaseOnStartup => false;

    protected virtual bool VerifyRuntimeRoleOnStartup => EffectiveUsesDualRoleRls;

    public virtual async Task InitializeAsync()
    {
        if (ShouldStartDefaultContainer)
        {
            _dbContainer ??= CreateContainer();
            await _dbContainer!.StartAsync();
            _containerStarted = true;
            return;
        }

        ValidateExternalConnection(EffectiveConnectionString, ConnectionVariable);
        if (EffectiveUsesDualRoleRls)
        {
            ValidateExternalConnection(
                EffectiveMigrationConnectionString,
                MigrationConnectionVariable
            );
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            RemoveExistingDatabaseRegistrations(services);

            var connStr = EffectiveConnectionString;
            var migrationConnStr = EffectiveMigrationConnectionString;
            var retryOnFailure = EnableRetryOnFailure;
            var usesDualRoleRls = EffectiveUsesDualRoleRls;

            var testDbOptions = new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
                ConnectionString = connStr,
                MigrationConnectionString = migrationConnStr,
                EnableRetryOnFailure = retryOnFailure,
            };
            services.AddSingleton(testDbOptions);

            foreach (var (moduleName, _) in RlsFixtureModuleCatalog.AllPostgreSqlContexts)
            {
                services.AddKeyedSingleton<DatabaseOptions>(moduleName, testDbOptions);
            }

            services.PostConfigure<DatabaseOptions>(opt =>
            {
                opt.Mode = "Single";
                opt.Provider = "PostgreSql";
                opt.ConnectionString = connStr;
                opt.MigrationConnectionString = migrationConnStr;
                opt.EnableRetryOnFailure = retryOnFailure;
            });

            services.PostConfigure<RowLevelSecurityOptions>(opt =>
            {
                opt.Enabled = true;
                opt.EnforcementMode = RlsEnforcementMode.Enforce;
                opt.VerifyRuntimeRoleOnStartup = VerifyRuntimeRoleOnStartup;
                opt.AllowUnrestrictedRuntimeRoleInDevelopment = false;
            });

            RegisterAllRuntimePostgreSqlContexts(services, connStr, retryOnFailure);
            ConfigureAdditionalServices(services);

            if (usesDualRoleRls)
            {
                PrepareDualRoleDatabase(connStr, migrationConnStr);
            }
            else
            {
                MigrateCoreSingleRoleContexts(services);
            }
        });

        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("BackgroundJobs:Enabled", EnableBackgroundJobs ? "true" : "false");
        // Testing is intentionally a non-Development environment, so the production-shaped
        // fail-closed policy remains active. Authorize only the loopback SPA origin used by
        // mutation/CSRF acceptance tests; never source this from process-global state.
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("Cors:AllowCredentials", "true");
        builder.UseSetting(
            "Database:RowLevelSecurity:VerifyRuntimeRoleOnStartup",
            VerifyRuntimeRoleOnStartup ? "true" : "false"
        );
        builder.UseEnvironment("Testing");
        ConfigureAdditionalSettings(builder);
    }

    public new virtual async Task DisposeAsync()
    {
        if (_containerStarted && _dbContainer is not null)
        {
            await _dbContainer.DisposeAsync().AsTask();
        }
    }

    protected virtual void ConfigureAdditionalServices(IServiceCollection services) { }

    protected virtual void ConfigureAdditionalSettings(IWebHostBuilder builder) { }

    protected virtual string ModuleConnectionString(string connectionString, string moduleName)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = $"{moduleName.ToLowerInvariant()},public",
        };

        return builder.ConnectionString;
    }

    private void RegisterAllRuntimePostgreSqlContexts(
        IServiceCollection services,
        string connStr,
        bool retryOnFailure
    )
    {
        AddContext<CoreDbContext, PostgreSqlCoreDbContext>(
            services,
            connStr,
            "Core",
            retryOnFailure
        );
        AddContext<IdentityDbContext, PostgreSqlIdentityDbContext>(
            services,
            connStr,
            "Identity",
            retryOnFailure
        );
        AddContext<EntitlementsDbContext, PostgreSqlEntitlementsDbContext>(
            services,
            connStr,
            "Entitlements",
            retryOnFailure
        );
        AddContext<ComplianceDbContext, PostgreSqlComplianceDbContext>(
            services,
            connStr,
            "Compliance",
            retryOnFailure
        );
        AddContext<MarketplaceDbContext, PostgreSqlMarketplaceDbContext>(
            services,
            connStr,
            "Marketplace",
            retryOnFailure
        );
        AddContext<PluginsDbContext, PostgreSqlPluginsDbContext>(
            services,
            connStr,
            "Plugins",
            retryOnFailure
        );
        AddContext<CustomFieldsDbContext, PostgreSqlCustomFieldsDbContext>(
            services,
            connStr,
            "CustomFields",
            retryOnFailure
        );
        AddContext<HrmsDbContext, PostgreSqlHrmsDbContext>(
            services,
            connStr,
            "Hrms",
            retryOnFailure
        );
        AddContext<WorkManagementDbContext, PostgreSqlWorkManagementDbContext>(
            services,
            connStr,
            "WorkManagement",
            retryOnFailure
        );
        AddContext<CommunicationDbContext, PostgreSqlCommunicationDbContext>(
            services,
            connStr,
            "Communication",
            retryOnFailure
        );
        AddContext<IntegrationsDbContext, PostgreSqlIntegrationsDbContext>(
            services,
            connStr,
            "Integrations",
            retryOnFailure
        );
        AddContext<MediaDbContext, PostgreSqlMediaDbContext>(
            services,
            connStr,
            "Media",
            retryOnFailure
        );
        AddContext<PartyKernelDbContext, PostgreSqlPartyKernelDbContext>(
            services,
            connStr,
            "PartyKernel",
            retryOnFailure
        );
        AddContext<AnalyticsDbContext, PostgreSqlAnalyticsDbContext>(
            services,
            connStr,
            "Analytics",
            retryOnFailure
        );
        AddContext<VenueDbContext, PostgreSqlVenueDbContext>(
            services,
            connStr,
            "Venue",
            retryOnFailure
        );
        AddContext<CatalogPricingDbContext, PostgreSqlCatalogPricingDbContext>(
            services,
            connStr,
            "CatalogPricing",
            retryOnFailure
        );
        AddContext<FinanceDbContext, PostgreSqlFinanceDbContext>(
            services,
            connStr,
            "Finance",
            retryOnFailure
        );
        AddContext<OrganizationCoreDbContext, PostgreSqlOrganizationCoreDbContext>(
            services,
            connStr,
            "OrganizationCore",
            retryOnFailure
        );
        AddContext<CRMDbContext, PostgreSqlCRMDbContext>(services, connStr, "CRM", retryOnFailure);
        AddContext<AcademyDbContext, PostgreSqlAcademyDbContext>(
            services,
            connStr,
            "Academy",
            retryOnFailure
        );
        AddContext<DataTransferDbContext, PostgreSqlDataTransferDbContext>(
            services,
            connStr,
            "DataTransfer",
            retryOnFailure
        );
        AddContext<SportsCoreDbContext, PostgreSqlSportsCoreDbContext>(
            services,
            connStr,
            "SportsCore",
            retryOnFailure
        );
    }

    private void AddContext<TBase, TPostgres>(
        IServiceCollection services,
        string connStr,
        string moduleName,
        bool retryOnFailure
    )
        where TBase : BaseDbContext
        where TPostgres : TBase
    {
        services.AddDbContext<TPostgres>(
            (sp, opt) => ConfigureRuntimeContext(sp, opt, connStr, moduleName, retryOnFailure)
        );
        services.AddScoped<TBase>(sp => sp.GetRequiredService<TPostgres>());
    }

    private void ConfigureRuntimeContext(
        IServiceProvider sp,
        DbContextOptionsBuilder opt,
        string connectionString,
        string moduleName,
        bool retryOnFailure
    )
    {
        opt.UseNpgsql(
            ModuleConnectionString(connectionString, moduleName),
            npgsql =>
            {
                if (retryOnFailure)
                {
                    npgsql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(1), null);
                }
            }
        );

        var rlsConn = sp.GetService<RlsDbConnectionInterceptor>();
        var rlsTx = sp.GetService<RlsDbTransactionInterceptor>();
        var rlsCmd = sp.GetService<RlsDbCommandInterceptor>();
        var writeGuard = sp.GetService<TenantWriteGuardInterceptor>();
        var interceptors = new object?[] { rlsConn, rlsTx, rlsCmd, writeGuard }
            .OfType<Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor>()
            .ToArray();
        if (interceptors.Length > 0)
        {
            opt.AddInterceptors(interceptors);
        }
    }

    private void PrepareDualRoleDatabase(string runtimeConnStr, string migrationConnStr)
    {
        var migratorUser = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithUsername("web-factory-migrator");

        foreach (var (moduleName, contextType) in RlsFixtureModuleCatalog.AllPostgreSqlContexts)
        {
            using var context = RlsFixtureModuleCatalog.CreatePostgreSqlContext(
                contextType,
                ModuleConnectionString(migrationConnStr, moduleName),
                migratorUser,
                []
            );
            MigrateContext(context);
        }

        using var provider = RlsFixtureSupport.BuildVerificationServiceProvider(
            RlsFixtureModuleCatalog.AllPostgreSqlContexts,
            DatabaseProvider.PostgreSql,
            runtimeConnStr,
            migrationConnStr,
            ctxType =>
            {
                var module = RlsFixtureModuleCatalog
                    .AllPostgreSqlContexts.First(m => m.ContextType == ctxType)
                    .ModuleName;
                return RlsFixtureModuleCatalog.CreatePostgreSqlContext(
                    ctxType,
                    ModuleConnectionString(migrationConnStr, module),
                    migratorUser,
                    []
                );
            }
        );
        var provisioner = provider.GetRequiredService<RlsPolicyProvisioner>();
        var applyResult = provisioner
            .ApplyAsync(provider, null, RlsEnforcementMode.Enforce, "Testing", dryRun: false)
            .GetAwaiter()
            .GetResult();
        if (!applyResult.Ok)
        {
            throw new InvalidOperationException(
                $"TestWebApplicationFactory dual-role RLS provisioning failed: {string.Join(" | ", applyResult.Errors)}"
            );
        }

        var runtimeRole = new NpgsqlConnectionStringBuilder(runtimeConnStr).Username;
        if (!string.IsNullOrWhiteSpace(runtimeRole))
        {
            RlsFixtureSupport
                .GrantAllPostgreSqlSchemasAsync(migrationConnStr, runtimeRole)
                .GetAwaiter()
                .GetResult();
        }
    }

    private static void MigrateCoreSingleRoleContexts(IServiceCollection services)
    {
        var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        MigrateContext(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<ComplianceDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<PluginsDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<HrmsDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<WorkManagementDbContext>());
        MigrateContext(scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>());
    }

    private static void RemoveExistingDatabaseRegistrations(IServiceCollection services)
    {
        var contextTypes = new HashSet<Type>(
            RlsFixtureModuleCatalog.AllPostgreSqlContexts.SelectMany(m =>
            {
                var baseType = m.ContextType.BaseType!;
                var ns = m.ContextType.Namespace!;
                var asm = m.ContextType.Assembly;
                return new[]
                {
                    baseType,
                    m.ContextType,
                    asm.GetType($"{ns}.SqlServer{m.ModuleName}DbContext"),
                    asm.GetType($"{ns}.Oracle{m.ModuleName}DbContext"),
                }.OfType<Type>();
            })
        );

        var toRemove = services
            .Where(d =>
                contextTypes.Contains(d.ServiceType)
                || (
                    d.ServiceType.IsGenericType
                    && d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>)
                )
                || d.ServiceType == typeof(DbContextOptions)
                || d.ServiceType == typeof(DatabaseOptions)
            )
            .ToList();

        foreach (var descriptor in toRemove)
        {
            services.Remove(descriptor);
        }
    }

    private static PostgreSqlContainer? CreateContainer()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
        {
            return null;
        }

        return new PostgreSqlBuilder("postgres:16-alpine").WithDatabase("scripe_test").Build();
    }

    private static void MigrateContext(BaseDbContext context)
    {
        context.EnsureSchemaCreatedAsync().GetAwaiter().GetResult();
        context.Database.Migrate();
    }

    private static void ValidateExternalConnection(string connectionString, string variableName)
    {
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var host = parsed.Host ?? string.Empty;
        var database = parsed.Database ?? string.Empty;
        var hostIsLoopback =
            host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || host.Equals("::1", StringComparison.OrdinalIgnoreCase);
        var databaseIsApprovedScratch =
            database.StartsWith(ApprovedDatabasePrefix, StringComparison.OrdinalIgnoreCase)
            && database.EndsWith("_TEST", StringComparison.OrdinalIgnoreCase);

        if (!hostIsLoopback || !databaseIsApprovedScratch)
        {
            throw new InvalidOperationException(
                $"{variableName} must target loopback and an {ApprovedDatabasePrefix}*_TEST database."
            );
        }
    }
}
