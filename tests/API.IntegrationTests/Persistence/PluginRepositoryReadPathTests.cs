
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence.Repositories;
using TestCommon.Authorization;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class PluginRepositoryReadPathTests : BaseIntegrationTest
{
    public PluginRepositoryReadPathTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task DefinitionReadOnlyMethods_ShouldNotTrackEntities()
    {
        var pluginId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

        await using (var context = CreateContext(tenantId))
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

        await using (var context = CreateContext(tenantId))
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

    /// <summary>
    /// The caller every context in this file is built with. Holds no permission and no role:
    /// these tests assert on repository read paths behind the DbContext tenant query filter,
    /// which reads only <c>TenantId</c> from the current user. Nothing here consults a
    /// permission, so nothing is granted.
    /// </summary>
    private static FakeCurrentUser PluginReadPathUser(Guid? tenantId) =>
        FakeCurrentUser.Authenticated()
            .WithUsername("plugin-read-path-test")
            .ForTenant(tenantId);

    private PostgreSqlPluginsDbContext CreateContext(
        Guid? tenantId = null
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlPluginsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlPluginsDbContext(
            options,
            CreateDatabaseOptions(),
            PluginReadPathUser(tenantId)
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
}
