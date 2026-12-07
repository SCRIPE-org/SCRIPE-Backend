using Academy.Infrastructure.Persistence;
using Analytics.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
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
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence;

namespace API.IntegrationTests.RowLevelSecurity;

internal static class RlsFixtureModuleCatalog
{
    internal static readonly (string ModuleName, Type ContextType)[] AllPostgreSqlContexts =
    [
        ("Core", typeof(PostgreSqlCoreDbContext)),
        ("Identity", typeof(PostgreSqlIdentityDbContext)),
        ("Entitlements", typeof(PostgreSqlEntitlementsDbContext)),
        ("Compliance", typeof(PostgreSqlComplianceDbContext)),
        ("CustomFields", typeof(PostgreSqlCustomFieldsDbContext)),
        ("Integrations", typeof(PostgreSqlIntegrationsDbContext)),
        ("CRM", typeof(PostgreSqlCRMDbContext)),
        ("Venue", typeof(PostgreSqlVenueDbContext)),
        ("PartyKernel", typeof(PostgreSqlPartyKernelDbContext)),
        ("Communication", typeof(PostgreSqlCommunicationDbContext)),
        ("Marketplace", typeof(PostgreSqlMarketplaceDbContext)),
        ("Plugins", typeof(PostgreSqlPluginsDbContext)),
        ("Media", typeof(PostgreSqlMediaDbContext)),
        ("Analytics", typeof(PostgreSqlAnalyticsDbContext)),
        ("CatalogPricing", typeof(PostgreSqlCatalogPricingDbContext)),
        ("Finance", typeof(PostgreSqlFinanceDbContext)),
        ("Hrms", typeof(PostgreSqlHrmsDbContext)),
        ("OrganizationCore", typeof(PostgreSqlOrganizationCoreDbContext)),
        ("WorkManagement", typeof(PostgreSqlWorkManagementDbContext)),
        ("Academy", typeof(PostgreSqlAcademyDbContext)),
        ("DataTransfer", typeof(PostgreSqlDataTransferDbContext)),
        ("SportsCore", typeof(PostgreSqlSportsCoreDbContext)),
    ];

    internal static readonly (string ModuleName, Type ContextType)[] CoreSqlServerContexts =
    [
        ("Core", typeof(SqlServerCoreDbContext)),
        ("Identity", typeof(SqlServerIdentityDbContext)),
        ("Integrations", typeof(SqlServerIntegrationsDbContext)),
        ("Entitlements", typeof(SqlServerEntitlementsDbContext)),
        ("CustomFields", typeof(SqlServerCustomFieldsDbContext)),
        ("CRM", typeof(SqlServerCRMDbContext)),
        ("Marketplace", typeof(SqlServerMarketplaceDbContext)),
    ];

    internal static BaseDbContext CreatePostgreSqlContext(
        Type contextType,
        string connectionString,
        ICurrentUser currentUser,
        IInterceptor[] interceptors,
        bool enableRetryOnFailure = false
    )
    {
        var builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType);
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
        builder.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MigrationsAssembly(contextType.Assembly.GetName().Name);
            if (enableRetryOnFailure)
            {
                npgsql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(1), null);
            }
        });

        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.PostgreSql.ToString(),
            ConnectionString = connectionString,
            EnableRetryOnFailure = enableRetryOnFailure,
            CommandTimeout = 60,
        };

        return (BaseDbContext)
            Activator.CreateInstance(contextType, builder.Options, dbOptions, currentUser)!;
    }
}
