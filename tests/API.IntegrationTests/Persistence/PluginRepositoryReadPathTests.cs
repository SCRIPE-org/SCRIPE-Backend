
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence.Repositories;

namespace API.IntegrationTests.Persistence;

public sealed class PluginRepositoryReadPathTests
{
    [Fact]
    public async Task DefinitionReadOnlyMethods_ShouldNotTrackEntities()
    {
        var pluginId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            context.PluginDefinitions.Add(
                new PluginDefinition
                {
                    Id = pluginId,
                    Key = "analytics",
                    Name = "Analytics",
                    NameAr = "Analytics",
                    Description = "Analytics plugin",
                    DescriptionAr = "Analytics plugin",
                    Status = PluginStatus.Published,
                    Tier = PluginTier.Tier2,
                }
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new PluginDefinitionRepository(context);

            var all = await repository.GetAllReadOnlyAsync();
            var byId = await repository.GetByIdReadOnlyAsync(pluginId);

            all.Should().ContainSingle();
            byId.Should().NotBeNull();
            context.ChangeTracker.Entries<PluginDefinition>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ExistsForTenantAsync_ShouldValidateOwnershipWithoutTracking()
    {
        var tenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var otherTenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var pluginId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var versionId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var installationId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot, tenantId))
        {
            context.PluginDefinitions.Add(CreateDefinition(pluginId));
            context.PluginVersions.Add(CreateVersion(versionId, pluginId));
            context.PluginInstallations.Add(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    PluginDefinitionId = pluginId,
                    PluginVersionId = versionId,
                    Status = InstallationStatus.Active,
                    InstalledAt = DateTime.UtcNow,
                    InstalledByUserId = Guid.NewGuid(),
                }
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot, tenantId))
        {
            var repository = new PluginInstallationRepository(context);

            var ownsInstallation = await repository.ExistsForTenantAsync(installationId, tenantId);
            var otherOwnsInstallation = await repository.ExistsForTenantAsync(
                installationId,
                otherTenantId
            );

            ownsInstallation.Should().BeTrue();
            otherOwnsInstallation.Should().BeFalse();
            context.ChangeTracker.Entries<PluginInstallation>().Should().BeEmpty();
        }
    }

    private static SqlServerPluginsDbContext CreateContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        Guid? tenantId = null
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

    private static DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = nameof(DatabaseProvider.SqlServer),
            ConnectionString = "Data Source=:memory:",
        };
    }

    private static PluginDefinition CreateDefinition(Guid id)
    {
        return new PluginDefinition
        {
            Id = id,
            Key = "analytics",
            Name = "Analytics",
            NameAr = "Analytics",
            Description = "Analytics plugin",
            DescriptionAr = "Analytics plugin",
            Status = PluginStatus.Published,
            Tier = PluginTier.Tier2,
        };
    }

    private static PluginVersion CreateVersion(Guid id, Guid pluginId)
    {
        return new PluginVersion
        {
            Id = id,
            PluginDefinitionId = pluginId,
            Version = "1.0.0",
            ManifestJson = "{}",
            IsLatest = true,
            ReleasedAt = DateTime.UtcNow,
        };
    }

    private sealed class TestCurrentUser(Guid? tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");

        public string? Username => "plugin-read-path-test";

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
