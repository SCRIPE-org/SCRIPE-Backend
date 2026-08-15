
using Compliance.Domain.Entities;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using FluentAssertions;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;
using WorkManagement.Domain.Entities;
using WorkManagement.Infrastructure.Persistence;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class TenantQueryFilterTests : BaseIntegrationTest
{
    public TenantQueryFilterTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeRequiredTenantIdsAndPreserveExistingQueryFilters()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        await using (var context = CreateEntitlementsContext(tenantA))
        {
            context.TenantPaymentGateways.AddRange(
                CreateGateway(tenantA, PaymentGatewayType.PayPal, "tenant-a-live"),
                CreateGateway(tenantB, PaymentGatewayType.PayPal, "tenant-b-live"),
                CreateGateway(tenantA, PaymentGatewayType.Paymob, "tenant-a-deleted", isDeleted: true)
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateEntitlementsContext(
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

        await using (var context = CreateMarketplaceContext(tenantA))
        {
            context.DeveloperProfiles.AddRange(
                CreateDeveloperProfile(tenantA, "tenant-a-developer"),
                CreateDeveloperProfile(tenantB, "tenant-b-developer")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateMarketplaceContext(
            tenantA
        );

        var developerNames = await tenantAContext
            .DeveloperProfiles
            .Select(profile => profile.DeveloperName)
            .ToListAsync();

        developerNames.Should().Equal("tenant-a-developer");

        await using var systemContext = CreateMarketplaceContext(null);

        var systemVisibleCount = await systemContext.DeveloperProfiles.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopePluginsTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var pluginDefinitionId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        await using (var context = CreatePluginsContext(tenantA))
        {
            context.PluginInstallations.AddRange(
                CreatePluginInstallation(tenantA, pluginDefinitionId),
                CreatePluginInstallation(tenantB, pluginDefinitionId)
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreatePluginsContext(tenantA);

        var visibleTenantIds = await tenantAContext
            .PluginInstallations
            .Select(installation => installation.TenantId)
            .ToListAsync();

        visibleTenantIds.Should().Equal(tenantA);

        await using var systemContext = CreatePluginsContext(null);

        var systemVisibleCount = await systemContext.PluginInstallations.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldExposeNullableGlobalRowsAndCurrentTenantRowsOnly()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        await using (var context = CreateComplianceContext(tenantA))
        {
            context.DataInventoryItems.AddRange(
                CreateInventoryItem(null, "global-email"),
                CreateInventoryItem(tenantA, "tenant-a-email"),
                CreateInventoryItem(tenantB, "tenant-b-email")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateComplianceContext(
            tenantA
        );

        var tenantAFields = await tenantAContext
            .DataInventoryItems
            .OrderBy(item => item.FieldName)
            .Select(item => item.FieldName)
            .ToListAsync();

        tenantAFields.Should().Equal("global-email", "tenant-a-email");

        await using var systemContext = CreateComplianceContext(null);

        var systemFields = await systemContext
            .DataInventoryItems
            .Select(item => item.FieldName)
            .ToListAsync();

        systemFields.Should().Equal("global-email");
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeHrmsTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        await using (var context = CreateHrmsContext(tenantA))
        {
            context.StaffMembers.AddRange(
                new StaffMember { Id = Guid.NewGuid(), TenantId = tenantA, FirstName = "TenantA", LastName = "User", IsActive = true },
                new StaffMember { Id = Guid.NewGuid(), TenantId = tenantB, FirstName = "TenantB", LastName = "User", IsActive = true }
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateHrmsContext(tenantA);

        var staffNames = await tenantAContext
            .StaffMembers
            .Select(s => s.FirstName)
            .ToListAsync();

        staffNames.Should().Equal("TenantA");

        await using var systemContext = CreateHrmsContext(null);

        var systemVisibleCount = await systemContext.StaffMembers.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeWorkManagementTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        await using (var context = CreateWorkManagementContext(tenantA))
        {
            context.WorkItems.AddRange(
                new WorkItem { Id = Guid.NewGuid(), TenantId = tenantA, Title = "TenantA Task" },
                new WorkItem { Id = Guid.NewGuid(), TenantId = tenantB, Title = "TenantB Task" }
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateWorkManagementContext(tenantA);

        var taskTitles = await tenantAContext
            .WorkItems
            .Select(w => w.Title)
            .ToListAsync();

        taskTitles.Should().Equal("TenantA Task");

        await using var systemContext = CreateWorkManagementContext(null);

        var systemVisibleCount = await systemContext.WorkItems.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeCustomFieldValueTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var fieldId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        await using (var context = CreateCustomFieldsContext(tenantA))
        {
            context.CustomFields.Add(new CustomField
            {
                Id = fieldId,
                TenantId = tenantA,
                EntityTypeKey = "party.person",
                Key = "shirt_size",
                LabelEn = "Shirt Size",
                ValueType = CustomFieldValueType.Text,
                IsActive = true,
            });
            await context.SaveChangesAsync();
        }

        await using (var context = CreateCustomFieldsContext(tenantA))
        {
            context.CustomFieldValues.AddRange(
                new CustomFieldValue
                {
                    Id = Guid.NewGuid(), TenantId = tenantA, CustomFieldId = fieldId,
                    EntityTypeKey = "party.person", OwnerEntityId = Guid.NewGuid(), ValueText = "tenant-a-value",
                },
                new CustomFieldValue
                {
                    Id = Guid.NewGuid(), TenantId = tenantB, CustomFieldId = fieldId,
                    EntityTypeKey = "party.person", OwnerEntityId = Guid.NewGuid(), ValueText = "tenant-b-value",
                }
            );
            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateCustomFieldsContext(tenantA);

        var visibleValues = await tenantAContext
            .CustomFieldValues
            .Select(v => v.ValueText)
            .ToListAsync();

        visibleValues.Should().Equal("tenant-a-value");

        await using var systemContext = CreateCustomFieldsContext(null);

        var systemVisibleCount = await systemContext.CustomFieldValues.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    private PostgreSqlHrmsDbContext CreateHrmsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlHrmsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlWorkManagementDbContext CreateWorkManagementContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlWorkManagementDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlWorkManagementDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlEntitlementsDbContext CreateEntitlementsContext(
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlEntitlementsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlMarketplaceDbContext CreateMarketplaceContext(
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlMarketplaceDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlMarketplaceDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlPluginsDbContext CreatePluginsContext(
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlPluginsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlPluginsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlComplianceDbContext CreateComplianceContext(
        Guid? tenantId
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlComplianceDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlComplianceDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            CreateDatabaseOptions(),
            new TestCurrentUser(tenantId)
        );
    }

    private DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = Factory.ConnectionString,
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
