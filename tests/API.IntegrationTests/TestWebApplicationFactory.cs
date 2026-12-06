using Analytics.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Infrastructure.Persistence;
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
using Npgsql;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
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
    private readonly PostgreSqlContainer? _dbContainer = CreateContainer();

    public TestWebApplicationFactory()
    {
        // API startup validates production credentials before WebApplicationFactory applies its
        // Testing environment. Force the test runner's prefixed configuration to use the local
        // no-send email adapter and disable asynchronous jobs before the host is constructed.
        Environment.SetEnvironmentVariable("SCRIPE_Email__Mode", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_Email__Provider", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_BackgroundJobs__Enabled", "false");
        Environment.SetEnvironmentVariable(
            "SCRIPE_Security__InternalApiKey",
            "integration-test-internal-api-key-0123456789abcdef"
        );
    }

    public string ConnectionString =>
        _externalConnectionString ?? _dbContainer!.GetConnectionString();

    public string MigrationConnectionString =>
        !string.IsNullOrWhiteSpace(_externalMigrationConnectionString)
            ? _externalMigrationConnectionString!
            : ConnectionString;

    public bool UsesDualRoleRls =>
        !string.IsNullOrWhiteSpace(_externalMigrationConnectionString);

    public async Task InitializeAsync()
    {
        if (_externalConnectionString is null)
        {
            await _dbContainer!.StartAsync();
            return;
        }

        ValidateExternalConnection(_externalConnectionString, ConnectionVariable);
        if (!string.IsNullOrWhiteSpace(_externalMigrationConnectionString))
        {
            ValidateExternalConnection(
                _externalMigrationConnectionString!,
                MigrationConnectionVariable
            );
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var contextTypes = new[]
            {
                typeof(IdentityDbContext),
                typeof(SqlServerIdentityDbContext),
                typeof(OracleIdentityDbContext),
                typeof(PostgreSqlIdentityDbContext),
                typeof(EntitlementsDbContext),
                typeof(SqlServerEntitlementsDbContext),
                typeof(OracleEntitlementsDbContext),
                typeof(PostgreSqlEntitlementsDbContext),
                typeof(ComplianceDbContext),
                typeof(SqlServerComplianceDbContext),
                typeof(OracleComplianceDbContext),
                typeof(PostgreSqlComplianceDbContext),
                typeof(MarketplaceDbContext),
                typeof(SqlServerMarketplaceDbContext),
                typeof(OracleMarketplaceDbContext),
                typeof(PostgreSqlMarketplaceDbContext),
                typeof(PluginsDbContext),
                typeof(SqlServerPluginsDbContext),
                typeof(OraclePluginsDbContext),
                typeof(PostgreSqlPluginsDbContext),
                typeof(CustomFieldsDbContext),
                typeof(SqlServerCustomFieldsDbContext),
                typeof(OracleCustomFieldsDbContext),
                typeof(PostgreSqlCustomFieldsDbContext),
                typeof(HrmsDbContext),
                typeof(SqlServerHrmsDbContext),
                typeof(OracleHrmsDbContext),
                typeof(PostgreSqlHrmsDbContext),
                typeof(WorkManagementDbContext),
                typeof(SqlServerWorkManagementDbContext),
                typeof(OracleWorkManagementDbContext),
                typeof(PostgreSqlWorkManagementDbContext),
                typeof(CommunicationDbContext),
                typeof(SqlServerCommunicationDbContext),
                typeof(OracleCommunicationDbContext),
                typeof(PostgreSqlCommunicationDbContext),
                typeof(IntegrationsDbContext),
                typeof(SqlServerIntegrationsDbContext),
                typeof(OracleIntegrationsDbContext),
                typeof(PostgreSqlIntegrationsDbContext),
                typeof(MediaDbContext),
                typeof(SqlServerMediaDbContext),
                typeof(OracleMediaDbContext),
                typeof(PostgreSqlMediaDbContext),
                typeof(PartyKernelDbContext),
                typeof(SqlServerPartyKernelDbContext),
                typeof(OraclePartyKernelDbContext),
                typeof(PostgreSqlPartyKernelDbContext),
                typeof(AnalyticsDbContext),
                typeof(SqlServerAnalyticsDbContext),
                typeof(OracleAnalyticsDbContext),
                typeof(PostgreSqlAnalyticsDbContext),
                typeof(VenueDbContext),
                typeof(SqlServerVenueDbContext),
                typeof(OracleVenueDbContext),
                typeof(PostgreSqlVenueDbContext),
                typeof(CatalogPricingDbContext),
                typeof(SqlServerCatalogPricingDbContext),
                typeof(OracleCatalogPricingDbContext),
                typeof(PostgreSqlCatalogPricingDbContext),
                typeof(FinanceDbContext),
                typeof(SqlServerFinanceDbContext),
                typeof(OracleFinanceDbContext),
                typeof(PostgreSqlFinanceDbContext),
                typeof(OrganizationCoreDbContext),
                typeof(SqlServerOrganizationCoreDbContext),
                typeof(OracleOrganizationCoreDbContext),
                typeof(PostgreSqlOrganizationCoreDbContext),
            };

            var toRemove = services
                .Where(d =>
                    contextTypes.Contains(d.ServiceType)
                    || (
                        d.ServiceType.IsGenericType
                        && d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>)
                    )
                    || d.ServiceType == typeof(DbContextOptions)
                )
                .ToList();

            foreach (var descriptor in toRemove)
            {
                services.Remove(descriptor);
            }

            var connStr = ConnectionString;
            var migrationConnStr = MigrationConnectionString;

            // Override the DatabaseOptions registration (both keyed and non-keyed)
            var optionsDescriptors = services
                .Where(d => d.ServiceType == typeof(DatabaseOptions))
                .ToList();

            foreach (var desc in optionsDescriptors)
            {
                services.Remove(desc);
            }

            var testDbOptions = new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
                ConnectionString = connStr,
                MigrationConnectionString = migrationConnStr,
                EnableRetryOnFailure = false,
            };
            services.AddSingleton(testDbOptions);

            var modules = new[]
            {
                "Identity",
                "Entitlements",
                "Compliance",
                "Marketplace",
                "Plugins",
                "CustomFields",
                "Hrms",
                "WorkManagement",
                "Communication",
                "Integrations",
                "Media",
                "PartyKernel",
                "Analytics",
                "Venue",
                "CatalogPricing",
                "Finance",
                "OrganizationCore",
            };
            foreach (var module in modules)
            {
                services.AddKeyedSingleton<DatabaseOptions>(module, testDbOptions);
            }

            static void ConfigureRuntimeContext(
                IServiceProvider sp,
                DbContextOptionsBuilder opt,
                string connectionString,
                string moduleName
            )
            {
                opt.UseNpgsql(ModuleConnectionString(connectionString, moduleName));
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

            services.AddDbContext<PostgreSqlIdentityDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Identity")
            );
            services.AddScoped<IdentityDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlIdentityDbContext>()
            );

            services.AddDbContext<PostgreSqlEntitlementsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Entitlements")
            );
            services.AddScoped<EntitlementsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlEntitlementsDbContext>()
            );

            services.AddDbContext<PostgreSqlComplianceDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Compliance")
            );
            services.AddScoped<ComplianceDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlComplianceDbContext>()
            );

            services.AddDbContext<PostgreSqlMarketplaceDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Marketplace")
            );
            services.AddScoped<MarketplaceDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlMarketplaceDbContext>()
            );

            services.AddDbContext<PostgreSqlPluginsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Plugins")
            );
            services.AddScoped<PluginsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlPluginsDbContext>()
            );

            services.AddDbContext<PostgreSqlCustomFieldsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "CustomFields")
            );
            services.AddScoped<CustomFieldsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlCustomFieldsDbContext>()
            );

            services.AddDbContext<PostgreSqlHrmsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Hrms")
            );
            services.AddScoped<HrmsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlHrmsDbContext>()
            );

            services.AddDbContext<PostgreSqlWorkManagementDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "WorkManagement")
            );
            services.AddScoped<WorkManagementDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlWorkManagementDbContext>()
            );

            services.AddDbContext<PostgreSqlCommunicationDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Communication")
            );
            services.AddScoped<CommunicationDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlCommunicationDbContext>()
            );

            services.AddDbContext<PostgreSqlIntegrationsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Integrations")
            );
            services.AddScoped<IntegrationsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlIntegrationsDbContext>()
            );

            // These contexts are composed into API DI and lookup providers enumerate all registered
            // providers. Bind them to the same approved scratch database so provider construction is
            // valid, but do not migrate or seed them in this lookup test.
            services.AddDbContext<PostgreSqlMediaDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Media")
            );
            services.AddScoped<MediaDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlMediaDbContext>()
            );

            services.AddDbContext<PostgreSqlPartyKernelDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "PartyKernel")
            );
            services.AddScoped<PartyKernelDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlPartyKernelDbContext>()
            );

            services.AddDbContext<PostgreSqlAnalyticsDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Analytics")
            );
            services.AddScoped<AnalyticsDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlAnalyticsDbContext>()
            );

            services.AddDbContext<PostgreSqlVenueDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Venue")
            );
            services.AddScoped<VenueDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlVenueDbContext>()
            );

            services.AddDbContext<PostgreSqlCatalogPricingDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "CatalogPricing")
            );
            services.AddScoped<CatalogPricingDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlCatalogPricingDbContext>()
            );

            services.AddDbContext<PostgreSqlFinanceDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "Finance")
            );
            services.AddScoped<FinanceDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlFinanceDbContext>()
            );

            services.AddDbContext<PostgreSqlOrganizationCoreDbContext>((sp, opt) =>
                ConfigureRuntimeContext(sp, opt, connStr, "OrganizationCore")
            );
            services.AddScoped<OrganizationCoreDbContext>(sp =>
                sp.GetRequiredService<PostgreSqlOrganizationCoreDbContext>()
            );

            // Ensure database is created and migrated using the privileged MigrationConnectionString
            // when dual-role RLS mode is active so runtime scripe_app never requires DDL privileges.
            if (UsesDualRoleRls)
            {
                var migrationOptions = new DatabaseOptions
                {
                    Mode = "Single",
                    Provider = "PostgreSql",
                    ConnectionString = migrationConnStr,
                    MigrationConnectionString = migrationConnStr,
                    EnableRetryOnFailure = false,
                };

                MigrateContext(
                    new PostgreSqlIdentityDbContext(
                        new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Identity"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlEntitlementsDbContext(
                        new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Entitlements"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlComplianceDbContext(
                        new DbContextOptionsBuilder<PostgreSqlComplianceDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Compliance"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlMarketplaceDbContext(
                        new DbContextOptionsBuilder<PostgreSqlMarketplaceDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Marketplace"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlPluginsDbContext(
                        new DbContextOptionsBuilder<PostgreSqlPluginsDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Plugins"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlCustomFieldsDbContext(
                        new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "CustomFields"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlHrmsDbContext(
                        new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "Hrms"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlWorkManagementDbContext(
                        new DbContextOptionsBuilder<PostgreSqlWorkManagementDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "WorkManagement"))
                            .Options,
                        migrationOptions
                    )
                );
                MigrateContext(
                    new PostgreSqlOrganizationCoreDbContext(
                        new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>()
                            .UseNpgsql(ModuleConnectionString(migrationConnStr, "OrganizationCore"))
                            .Options,
                        migrationOptions
                    )
                );
            }
            else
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
        });

        builder.UseSetting("SeedDatabase:SuperAdminInitialPassword", "IntegrationTest!2026");
        builder.UseSetting("SeedDatabase:ScripeTenantAdminInitialPassword", "IntegrationTest!2026");
        builder.UseEnvironment("Testing");
    }

    public new async Task DisposeAsync()
    {
        if (_dbContainer is not null)
        {
            await _dbContainer.DisposeAsync().AsTask();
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

    private static string ModuleConnectionString(string connectionString, string moduleName)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = $"{moduleName.ToLowerInvariant()},public",
        };

        return builder.ConnectionString;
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
