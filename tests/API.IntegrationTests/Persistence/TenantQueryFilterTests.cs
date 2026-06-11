
using Compliance.Domain.Entities;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using FluentAssertions;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;

namespace API.IntegrationTests.Persistence;

public sealed class TenantQueryFilterTests
{
    [Fact]
    public async Task TenantFilters_ShouldScopeRequiredTenantIdsAndPreserveExistingQueryFilters()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var databaseRoot = new InMemoryDatabaseRoot();
        var databaseName = Guid.NewGuid().ToString();

        await using (var context = CreateEntitlementsContext(databaseName, databaseRoot, tenantA))
        {
            context.TenantPaymentGateways.AddRange(
                CreateGateway(tenantA, PaymentGatewayType.PayPal, "tenant-a-live"),
                CreateGateway(tenantB, PaymentGatewayType.PayPal, "tenant-b-live"),
                CreateGateway(tenantA, PaymentGatewayType.Paymob, "tenant-a-deleted", isDeleted: true)
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateEntitlementsContext(
            databaseName,
            databaseRoot,
            tenantA
        );

        var visibleLabels = await tenantAContext
            .TenantPaymentGateways
            .OrderBy(gateway => gateway.DisplayLabel)
            .Select(gateway => gateway.DisplayLabel)
            .ToListAsync();

        visibleLabels.Should().Equal("tenant-a-live");

        var unfilteredCount = await tenantAContext
            .TenantPaymentGateways
            .IgnoreQueryFilters()
            .CountAsync();

        unfilteredCount.Should().Be(3);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeMarketplaceTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var databaseRoot = new InMemoryDatabaseRoot();
        var databaseName = Guid.NewGuid().ToString();

        await using (var context = CreateMarketplaceContext(databaseName, databaseRoot, tenantA))
        {
            context.DeveloperProfiles.AddRange(
                CreateDeveloperProfile(tenantA, "tenant-a-developer"),
                CreateDeveloperProfile(tenantB, "tenant-b-developer")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateMarketplaceContext(
            databaseName,
            databaseRoot,
            tenantA
        );

        var developerNames = await tenantAContext
            .DeveloperProfiles
            .Select(profile => profile.DeveloperName)
            .ToListAsync();

        developerNames.Should().Equal("tenant-a-developer");

        await using var systemContext = CreateMarketplaceContext(databaseName, databaseRoot, null);

        var systemVisibleCount = await systemContext.DeveloperProfiles.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopePluginsTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var pluginDefinitionId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseRoot = new InMemoryDatabaseRoot();
        var databaseName = Guid.NewGuid().ToString();

        await using (var context = CreatePluginsContext(databaseName, databaseRoot, tenantA))
        {
            context.PluginInstallations.AddRange(
                CreatePluginInstallation(tenantA, pluginDefinitionId),
                CreatePluginInstallation(tenantB, pluginDefinitionId)
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreatePluginsContext(databaseName, databaseRoot, tenantA);

        var visibleTenantIds = await tenantAContext
            .PluginInstallations
            .Select(installation => installation.TenantId)
            .ToListAsync();

        visibleTenantIds.Should().Equal(tenantA);

        await using var systemContext = CreatePluginsContext(databaseName, databaseRoot, null);

        var systemVisibleCount = await systemContext.PluginInstallations.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldExposeNullableGlobalRowsAndCurrentTenantRowsOnly()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var databaseRoot = new InMemoryDatabaseRoot();
        var databaseName = Guid.NewGuid().ToString();

        await using (var context = CreateComplianceContext(databaseName, databaseRoot, tenantA))
        {
            context.DataInventoryItems.AddRange(
                CreateInventoryItem(null, "global-email"),
                CreateInventoryItem(tenantA, "tenant-a-email"),
                CreateInventoryItem(tenantB, "tenant-b-email")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateComplianceContext(
            databaseName,
            databaseRoot,
            tenantA
        );

        var tenantAFields = await tenantAContext
            .DataInventoryItems
            .OrderBy(item => item.FieldName)
            .Select(item => item.FieldName)
            .ToListAsync();

        tenantAFields.Should().Equal("global-email", "tenant-a-email");

        await using var systemContext = CreateComplianceContext(databaseName, databaseRoot, null);

        var systemFields = await systemContext
            .DataInventoryItems
            .Select(item => item.FieldName)
            .ToListAsync();

        systemFields.Should().Equal("global-email");
    }

    private static SqlServerEntitlementsDbContext CreateEntitlementsContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerEntitlementsDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerEntitlementsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private static SqlServerMarketplaceDbContext CreateMarketplaceContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerMarketplaceDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerMarketplaceDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private static SqlServerPluginsDbContext CreatePluginsContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerPluginsDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerPluginsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private static SqlServerComplianceDbContext CreateComplianceContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerComplianceDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerComplianceDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private static DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = nameof(DatabaseProvider.SqlServer),
            ConnectionString = "Data Source=:memory:",
        };
    }

    private static TenantPaymentGateway CreateGateway(
        Guid tenantId,
        PaymentGatewayType gateway,
        string label,
        bool isDeleted = false
    )
    {
        return new TenantPaymentGateway
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Gateway = gateway,
            DisplayLabel = label,
            MerchantId = label,
            IsDeleted = isDeleted,
        };
    }

    private static DataInventoryItem CreateInventoryItem(Guid? tenantId, string fieldName)
    {
        return new DataInventoryItem
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ModuleName = "Identity",
            EntityName = "User",
            FieldName = fieldName,
        };
    }

    private static DeveloperProfile CreateDeveloperProfile(Guid tenantId, string developerName)
    {
        return new DeveloperProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DeveloperName = developerName,
            SupportEmail = $"{developerName}@example.test",
        };
    }

    private static PluginInstallation CreatePluginInstallation(
        Guid tenantId,
        Guid pluginDefinitionId
    )
    {
        return new PluginInstallation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PluginDefinitionId = pluginDefinitionId,
            PluginVersionId = Guid.NewGuid(),
            Status = InstallationStatus.Active,
            InstalledAt = DateTime.UtcNow,
            InstalledByUserId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        };
    }

    private sealed class TestCurrentUser(Guid? tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");

        public string? Username => "tenant-filter-test";

        public bool IsAuthenticated => true;

        public bool IsAdmin => true;

        public bool IsSuperAdmin => false;

        public bool IsSystemProtectedAdmin => false;

        public Guid? TenantId => tenantId;

        public Guid? ClaimTenantId => tenantId;

        public string? TenantHierarchyPath => null;

        public bool IncludeChildTenants => false;

        public Guid? ContextTenantId => null;

        public IEnumerable<string> Roles => Array.Empty<string>();

        public IEnumerable<string> Permissions => Array.Empty<string>();

        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();

        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();

        public string? IpAddress => null;

        public string? UserAgent => null;

        public bool HasPermission(string permission)
        {
            return true;
        }

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId)
        {
            return CanAccessTenant(targetTenantId);
        }

        public bool CanAccessTenant(Guid? targetTenantId)
        {
            return targetTenantId is null || targetTenantId == tenantId;
        }

        public bool HasRole(string role)
        {
            return false;
        }

        public string? GetClaim(string claimType)
        {
            return null;
        }
    }
}
