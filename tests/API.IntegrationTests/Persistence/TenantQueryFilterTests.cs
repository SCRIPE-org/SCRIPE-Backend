using AstraFlow.Assertions;
using Compliance.Domain.Entities;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;
using TestCommon.Authorization;
using WorkManagement.Domain.Entities;
using WorkManagement.Infrastructure.Persistence;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class TenantQueryFilterTests : BaseIntegrationTest
{
    public TenantQueryFilterTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task TenantFilters_ShouldScopeRequiredTenantIdsAndPreserveExistingQueryFilters()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        using (SeedingScope.Begin())
        await using (var context = CreateEntitlementsContext(tenantA, forSeeding: true))
        {
            context.TenantPaymentGateways.AddRange(
                CreateGateway(tenantA, PaymentGatewayType.PayPal, "tenant-a-live"),
                CreateGateway(tenantB, PaymentGatewayType.PayPal, "tenant-b-live"),
                CreateGateway(
                    tenantA,
                    PaymentGatewayType.Paymob,
                    "tenant-a-deleted",
                    isDeleted: true
                )
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateEntitlementsContext(tenantA);

        var visibleLabels = await tenantAContext
            .TenantPaymentGateways.OrderBy(gateway => gateway.DisplayLabel)
            .Select(gateway => gateway.DisplayLabel)
            .ToListAsync();

        visibleLabels.Should().Equal("tenant-a-live");

        var unfilteredCount = await tenantAContext
            .TenantPaymentGateways.IgnoreQueryFilters()
            .CountAsync();

        // Under dual-role DB-RLS (scripe_app), IgnoreQueryFilters() strips EF Core's soft-delete and
        // tenant filters, yet PostgreSQL RLS still fences Tenant B out (returning only Tenant A's 2 rows).
        // Under single-role non-RLS Testcontainers, EF IgnoreQueryFilters() sees all 3 rows.
        unfilteredCount.Should().Be(Factory.UsesDualRoleRls ? 2 : 3);
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeMarketplaceTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        using (SeedingScope.Begin())
        await using (var context = CreateMarketplaceContext(tenantA, forSeeding: true))
        {
            context.DeveloperProfiles.AddRange(
                CreateDeveloperProfile(tenantA, "tenant-a-developer"),
                CreateDeveloperProfile(tenantB, "tenant-b-developer")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateMarketplaceContext(tenantA);

        var developerNames = await tenantAContext
            .DeveloperProfiles.Select(profile => profile.DeveloperName)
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

        using (SeedingScope.Begin())
        await using (var context = CreatePluginsContext(tenantA, forSeeding: true))
        {
            context.PluginInstallations.AddRange(
                CreatePluginInstallation(tenantA, pluginDefinitionId),
                CreatePluginInstallation(tenantB, pluginDefinitionId)
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreatePluginsContext(tenantA);

        var visibleTenantIds = await tenantAContext
            .PluginInstallations.Select(installation => installation.TenantId)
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

        using (SeedingScope.Begin())
        await using (var context = CreateComplianceContext(tenantA, forSeeding: true))
        {
            context.DataInventoryItems.AddRange(
                CreateInventoryItem(null, "global-email"),
                CreateInventoryItem(tenantA, "tenant-a-email"),
                CreateInventoryItem(tenantB, "tenant-b-email")
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateComplianceContext(tenantA);

        var tenantAFields = await tenantAContext
            .DataInventoryItems.OrderBy(item => item.FieldName)
            .Select(item => item.FieldName)
            .ToListAsync();

        tenantAFields.Should().Equal("global-email", "tenant-a-email");

        await using var systemContext = CreateComplianceContext(null);

        var systemFields = await systemContext
            .DataInventoryItems.Select(item => item.FieldName)
            .ToListAsync();

        systemFields.Should().Equal("global-email");
    }

    [Fact]
    public async Task TenantFilters_ShouldScopeHrmsTenantRows()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        using (SeedingScope.Begin())
        await using (var context = CreateHrmsContext(tenantA, forSeeding: true))
        {
            context.StaffMembers.AddRange(
                new StaffMember
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    FirstName = "TenantA",
                    LastName = "User",
                    IsActive = true,
                },
                new StaffMember
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB,
                    FirstName = "TenantB",
                    LastName = "User",
                    IsActive = true,
                }
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateHrmsContext(tenantA);

        var staffNames = await tenantAContext.StaffMembers.Select(s => s.FirstName).ToListAsync();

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

        using (SeedingScope.Begin())
        await using (var context = CreateWorkManagementContext(tenantA, forSeeding: true))
        {
            context.WorkItems.AddRange(
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    Title = "TenantA Task",
                },
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB,
                    Title = "TenantB Task",
                }
            );

            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateWorkManagementContext(tenantA);

        var taskTitles = await tenantAContext.WorkItems.Select(w => w.Title).ToListAsync();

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

        using (SeedingScope.Begin())
        await using (var context = CreateCustomFieldsContext(tenantA, forSeeding: true))
        {
            context.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantA,
                    EntityTypeKey = "party.person",
                    Key = "shirt_size",
                    LabelEn = "Shirt Size",
                    ValueType = CustomFieldValueType.Text,
                    IsActive = true,
                }
            );
            await context.SaveChangesAsync();
        }

        using (SeedingScope.Begin())
        await using (var context = CreateCustomFieldsContext(tenantA, forSeeding: true))
        {
            context.CustomFieldValues.AddRange(
                new CustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    CustomFieldId = fieldId,
                    EntityTypeKey = "party.person",
                    OwnerEntityId = Guid.NewGuid(),
                    ValueText = "tenant-a-value",
                },
                new CustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB,
                    CustomFieldId = fieldId,
                    EntityTypeKey = "party.person",
                    OwnerEntityId = Guid.NewGuid(),
                    ValueText = "tenant-b-value",
                }
            );
            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateCustomFieldsContext(tenantA);

        var visibleValues = await tenantAContext
            .CustomFieldValues.Select(v => v.ValueText)
            .ToListAsync();

        visibleValues.Should().Equal("tenant-a-value");

        await using var systemContext = CreateCustomFieldsContext(null);

        var systemVisibleCount = await systemContext.CustomFieldValues.CountAsync();

        systemVisibleCount.Should().Be(0);
    }

    private PostgreSqlHrmsDbContext CreateHrmsContext(Guid? tenantId, bool forSeeding = false)
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlHrmsDbContext>(user, forSeeding);
        return new PostgreSqlHrmsDbContext(options, CreateDatabaseOptions(forSeeding), user);
    }

    private PostgreSqlWorkManagementDbContext CreateWorkManagementContext(
        Guid? tenantId,
        bool forSeeding = false
    )
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlWorkManagementDbContext>(user, forSeeding);
        return new PostgreSqlWorkManagementDbContext(
            options,
            CreateDatabaseOptions(forSeeding),
            user
        );
    }

    private PostgreSqlEntitlementsDbContext CreateEntitlementsContext(
        Guid? tenantId,
        bool forSeeding = false
    )
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlEntitlementsDbContext>(user, forSeeding);
        return new PostgreSqlEntitlementsDbContext(
            options,
            CreateDatabaseOptions(forSeeding),
            user
        );
    }

    private PostgreSqlMarketplaceDbContext CreateMarketplaceContext(
        Guid? tenantId,
        bool forSeeding = false
    )
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlMarketplaceDbContext>(user, forSeeding);
        return new PostgreSqlMarketplaceDbContext(
            options,
            CreateDatabaseOptions(forSeeding),
            user
        );
    }

    private PostgreSqlPluginsDbContext CreatePluginsContext(Guid? tenantId, bool forSeeding = false)
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlPluginsDbContext>(user, forSeeding);
        return new PostgreSqlPluginsDbContext(options, CreateDatabaseOptions(forSeeding), user);
    }

    private PostgreSqlComplianceDbContext CreateComplianceContext(
        Guid? tenantId,
        bool forSeeding = false
    )
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlComplianceDbContext>(user, forSeeding);
        return new PostgreSqlComplianceDbContext(options, CreateDatabaseOptions(forSeeding), user);
    }

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(
        Guid? tenantId,
        bool forSeeding = false
    )
    {
        var user = TenantFilterUser(tenantId);
        var options = BuildOptions<PostgreSqlCustomFieldsDbContext>(user, forSeeding);
        return new PostgreSqlCustomFieldsDbContext(
            options,
            CreateDatabaseOptions(forSeeding),
            user
        );
    }

    private DbContextOptions<TContext> BuildOptions<TContext>(
        ICurrentUser currentUser,
        bool forSeeding
    )
        where TContext : DbContext
    {
        var connectionString = forSeeding
            ? Factory.MigrationConnectionString
            : Factory.ConnectionString;
        var builder = new DbContextOptionsBuilder<TContext>().UseNpgsql(connectionString);

        if (!forSeeding && Factory.UsesDualRoleRls)
        {
            var rlsOptions = Microsoft.Extensions.Options.Options.Create(
                new RowLevelSecurityOptions
                {
                    Enabled = true,
                    EnforcementMode = RlsEnforcementMode.Enforce,
                }
            );
            var accessor = new RlsSessionContextAccessor(currentUser);
            var tracker = new RlsSessionStateTracker();
            builder.AddInterceptors(
                new RlsDbConnectionInterceptor(
                    accessor,
                    tracker,
                    rlsOptions,
                    NullLogger<RlsDbConnectionInterceptor>.Instance
                ),
                new RlsDbTransactionInterceptor(accessor, tracker, rlsOptions),
                new RlsDbCommandInterceptor(
                    accessor,
                    tracker,
                    rlsOptions,
                    NullLogger<RlsDbCommandInterceptor>.Instance
                ),
                new TenantWriteGuardInterceptor(
                    accessor,
                    rlsOptions,
                    NullLogger<TenantWriteGuardInterceptor>.Instance
                )
            );
        }

        return builder.Options;
    }

    /// <summary>
    /// The caller every context in this file is built with. Deliberately holds no permission
    /// and no role: these tests assert on the DbContext tenant query filter, which reads
    /// nothing from <see cref="Core.Application.Abstractions.ICurrentUser"/> except
    /// <c>TenantId</c>. Granting anything here would be noise that implies the filter consults
    /// authorization when it does not.
    /// </summary>
    private static FakeCurrentUser TenantFilterUser(Guid? tenantId) =>
        FakeCurrentUser.Authenticated().WithUsername("tenant-filter-test").ForTenant(tenantId);

    private DatabaseOptions CreateDatabaseOptions(bool forSeeding = false)
    {
        var connectionString = forSeeding
            ? Factory.MigrationConnectionString
            : Factory.ConnectionString;
        return new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            MigrationConnectionString = Factory.MigrationConnectionString,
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
}
