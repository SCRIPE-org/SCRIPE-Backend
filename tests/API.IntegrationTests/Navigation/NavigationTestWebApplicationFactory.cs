using Analytics.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Infrastructure.Database;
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
using Npgsql;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Venue.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence;

namespace API.IntegrationTests.Navigation;

/// <summary>
/// Isolated <see cref="WebApplicationFactory{TEntryPoint}"/> for navigation baseline and
/// post-refactor SQL instrumentation tests. Mirrors <see cref="TestWebApplicationFactory"/> while:
/// 1) Re-registering all 19 module DbContexts including CRM and DataTransfer;
/// 2) Supplying seed passwords via SCRIPE_* environment variables instead of
///    <c>builder.UseSetting("SeedDatabase:...", ...)</c> so <c>SeedingExtensions</c>'s
///    <c>--seed*</c> CLI check does not misclassify host settings as CLI seed mode.
/// </summary>
public sealed class NavigationTestWebApplicationFactory
    : WebApplicationFactory<Program>,
        IAsyncLifetime
{
    private const string ApprovedDatabasePrefix = "SCRIPE_SHARED_SF_API_";
    private readonly string? _externalConnectionString = Environment.GetEnvironmentVariable(
        TestWebApplicationFactory.ConnectionVariable
    );
    private readonly PostgreSqlContainer? _dbContainer;

    public NavigationTestWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("SCRIPE_Email__Mode", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_Email__Provider", "Dev");
        Environment.SetEnvironmentVariable("SCRIPE_BackgroundJobs__Enabled", "false");
        Environment.SetEnvironmentVariable(
            "SCRIPE_SeedDatabase__SuperAdminInitialPassword",
            "IntegrationTest!2026"
        );
        Environment.SetEnvironmentVariable(
            "SCRIPE_SeedDatabase__ScripeTenantAdminInitialPassword",
            "IntegrationTest!2026"
        );
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_Security__InternalApiKey")
            )
        )
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_Security__InternalApiKey",
                "navigation-integration-test-internal-key-min-32chars"
            );
        }

        _dbContainer = string.IsNullOrWhiteSpace(_externalConnectionString)
            ? new PostgreSqlBuilder("postgres:16-alpine").WithDatabase("scripe_test").Build()
            : null;
    }

    public string ConnectionString =>
        _externalConnectionString ?? _dbContainer!.GetConnectionString();

    public async Task InitializeAsync()
    {
        if (_externalConnectionString is null)
        {
            await _dbContainer!.StartAsync();
            return;
        }

        ValidateExternalConnection(_externalConnectionString);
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
                typeof(CRMDbContext),
                typeof(SqlServerCRMDbContext),
                typeof(OracleCRMDbContext),
                typeof(PostgreSqlCRMDbContext),
                typeof(DataTransferDbContext),
                typeof(SqlServerDataTransferDbContext),
                typeof(OracleDataTransferDbContext),
                typeof(PostgreSqlDataTransferDbContext),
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
                "CRM",
                "DataTransfer",
            };
            foreach (var module in modules)
            {
                services.AddKeyedSingleton<DatabaseOptions>(module, testDbOptions);
            }

            RegisterModule<IdentityDbContext, PostgreSqlIdentityDbContext>(
                services,
                connStr,
                "Identity"
            );
            RegisterModule<EntitlementsDbContext, PostgreSqlEntitlementsDbContext>(
                services,
                connStr,
                "Entitlements"
            );
            RegisterModule<ComplianceDbContext, PostgreSqlComplianceDbContext>(
                services,
                connStr,
                "Compliance"
            );
            RegisterModule<MarketplaceDbContext, PostgreSqlMarketplaceDbContext>(
                services,
                connStr,
                "Marketplace"
            );
            RegisterModule<PluginsDbContext, PostgreSqlPluginsDbContext>(
                services,
                connStr,
                "Plugins"
            );
            RegisterModule<CustomFieldsDbContext, PostgreSqlCustomFieldsDbContext>(
                services,
                connStr,
                "CustomFields"
            );
            RegisterModule<HrmsDbContext, PostgreSqlHrmsDbContext>(services, connStr, "Hrms");
            RegisterModule<WorkManagementDbContext, PostgreSqlWorkManagementDbContext>(
                services,
                connStr,
                "WorkManagement"
            );
            RegisterModule<CommunicationDbContext, PostgreSqlCommunicationDbContext>(
                services,
                connStr,
                "Communication"
            );
            RegisterModule<IntegrationsDbContext, PostgreSqlIntegrationsDbContext>(
                services,
                connStr,
                "Integrations"
            );
            RegisterModule<MediaDbContext, PostgreSqlMediaDbContext>(services, connStr, "Media");
            RegisterModule<PartyKernelDbContext, PostgreSqlPartyKernelDbContext>(
                services,
                connStr,
                "PartyKernel"
            );
            RegisterModule<AnalyticsDbContext, PostgreSqlAnalyticsDbContext>(
                services,
                connStr,
                "Analytics"
            );
            RegisterModule<VenueDbContext, PostgreSqlVenueDbContext>(services, connStr, "Venue");
            RegisterModule<CatalogPricingDbContext, PostgreSqlCatalogPricingDbContext>(
                services,
                connStr,
                "CatalogPricing"
            );
            RegisterModule<FinanceDbContext, PostgreSqlFinanceDbContext>(
                services,
                connStr,
                "Finance"
            );
            RegisterModule<OrganizationCoreDbContext, PostgreSqlOrganizationCoreDbContext>(
                services,
                connStr,
                "OrganizationCore"
            );
            RegisterModule<CRMDbContext, PostgreSqlCRMDbContext>(services, connStr, "CRM");
            RegisterModule<DataTransferDbContext, PostgreSqlDataTransferDbContext>(
                services,
                connStr,
                "DataTransfer"
            );

            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();

            Migrate<IdentityDbContext>(scope.ServiceProvider);
            Migrate<EntitlementsDbContext>(scope.ServiceProvider);
            Migrate<ComplianceDbContext>(scope.ServiceProvider);
            Migrate<MarketplaceDbContext>(scope.ServiceProvider);
            Migrate<PluginsDbContext>(scope.ServiceProvider);
            Migrate<CustomFieldsDbContext>(scope.ServiceProvider);
            Migrate<HrmsDbContext>(scope.ServiceProvider);
            Migrate<WorkManagementDbContext>(scope.ServiceProvider);
            Migrate<OrganizationCoreDbContext>(scope.ServiceProvider);
            Migrate<CRMDbContext>(scope.ServiceProvider);
            Migrate<DataTransferDbContext>(scope.ServiceProvider);
        });

        builder.UseEnvironment("Testing");
    }

    public new async Task DisposeAsync()
    {
        if (_dbContainer is not null)
        {
            await _dbContainer.DisposeAsync().AsTask();
        }
    }

    private static void RegisterModule<TBase, TPostgres>(
        IServiceCollection services,
        string connectionString,
        string moduleName
    )
        where TBase : DbContext
        where TPostgres : TBase
    {
        services.AddDbContext<TPostgres>(opt =>
            opt.UseNpgsql(ModuleConnectionString(connectionString, moduleName))
        );
        services.AddScoped<TBase>(sp => sp.GetRequiredService<TPostgres>());
    }

    private static void Migrate<TContext>(IServiceProvider sp)
        where TContext : BaseDbContext
    {
        var db = sp.GetRequiredService<TContext>();
        db.EnsureSchemaCreatedAsync().GetAwaiter().GetResult();
        db.Database.Migrate();
    }

    private static string ModuleConnectionString(string connectionString, string moduleName)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = $"{moduleName.ToLowerInvariant()},public",
        };

        return builder.ConnectionString;
    }

    private static void ValidateExternalConnection(string connectionString)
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
                $"{TestWebApplicationFactory.ConnectionVariable} must target loopback and an {ApprovedDatabasePrefix}*_TEST database."
            );
        }
    }
}
