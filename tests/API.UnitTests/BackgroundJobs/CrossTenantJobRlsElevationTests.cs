using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.BackgroundJobs;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.BackgroundJobs;
using Plugins.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence.Repositories;
using Xunit;

namespace API.UnitTests.BackgroundJobs;

/// <summary>
/// Verifies cross-tenant Integrations and Plugins background jobs and repository lookups
/// activate and restore audited <see cref="RlsElevationScope"/> frames while respecting
/// soft-delete invariants and keeping outbound HTTP probes unelevated.
/// </summary>
public sealed class CrossTenantJobRlsElevationTests
{
    private static SqlServerIntegrationsDbContext CreateIntegrationsDb()
    {
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        return new SqlServerIntegrationsDbContext(options, new DatabaseOptions(), currentUser);
    }

    private static SqlServerPluginsDbContext CreatePluginsDb()
    {
        var options = new DbContextOptionsBuilder<SqlServerPluginsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        return new SqlServerPluginsDbContext(options, new DatabaseOptions(), currentUser);
    }

    private static ApiKey CreateApiKey(
        Guid tenantId,
        string name,
        int quotaResetDay,
        bool isDeleted = false,
        DateTime? revokedAt = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name,
            KeyHash = Guid.NewGuid().ToString("N"),
            Prefix = "scr_",
            MonthlyQuota = 100,
            AlertThresholdPercent = 80,
            QuotaResetDay = quotaResetDay,
            IsDeleted = isDeleted,
            RevokedAt = revokedAt,
        };

    [Fact]
    public async Task ApiKeyQuotaAlertJob_ShouldElevateAndScanCrossTenantActiveKeys_ThenRestoreNone()
    {
        using var db = CreateIntegrationsDb();
        var activeA = CreateApiKey(Guid.NewGuid(), "key-a", 1);
        var activeB = CreateApiKey(Guid.NewGuid(), "key-b", 1);
        var deleted = CreateApiKey(Guid.NewGuid(), "key-del", 1, isDeleted: true);
        var revoked = CreateApiKey(
            Guid.NewGuid(),
            "key-rev",
            1,
            revokedAt: DateTime.UtcNow.AddDays(-1)
        );
        db.ApiKeys.AddRange(activeA, activeB, deleted, revoked);
        await db.SaveChangesAsync();

        var cache = Substitute.For<ICacheService>();
        var counterStore = Substitute.For<IApiKeyCounterStore>();
        var observedReasons = new List<RlsElevationReason>();
        var lookedUpKeys = new List<string>();
        counterStore
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                observedReasons.Add(RlsElevationScope.AmbientReason);
                lookedUpKeys.Add(ci.Arg<string>());
                return ci.Arg<string>().StartsWith("quota:apikey:", StringComparison.Ordinal)
                    ? 95L
                    : (long?)null;
            });

        var job = new ApiKeyQuotaAlertJob(
            db,
            cache,
            counterStore,
            NullLogger<ApiKeyQuotaAlertJob>.Instance
        );
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
        await job.ExecuteAsync(CancellationToken.None);

        observedReasons.Should().NotBeEmpty();
        observedReasons.All(r => r == RlsElevationReason.BackgroundJob).Should().BeTrue();
        lookedUpKeys.Any(k => k.Contains(activeA.Id.ToString())).Should().BeTrue();
        lookedUpKeys.Any(k => k.Contains(activeB.Id.ToString())).Should().BeTrue();
        lookedUpKeys.Any(k => k.Contains(deleted.Id.ToString())).Should().BeFalse();
        lookedUpKeys.Any(k => k.Contains(revoked.Id.ToString())).Should().BeFalse();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task ApiKeyQuotaResetJob_ShouldElevateAndResetCrossTenantMatchingDayKeys_ThenRestoreNone()
    {
        using var db = CreateIntegrationsDb();
        var today = DateTime.UtcNow.Day;
        var activeA = CreateApiKey(Guid.NewGuid(), "reset-a", today);
        var activeB = CreateApiKey(Guid.NewGuid(), "reset-b", today);
        var deleted = CreateApiKey(Guid.NewGuid(), "reset-del", today, isDeleted: true);
        var revoked = CreateApiKey(
            Guid.NewGuid(),
            "reset-rev",
            today,
            revokedAt: DateTime.UtcNow.AddDays(-1)
        );
        db.ApiKeys.AddRange(activeA, activeB, deleted, revoked);
        await db.SaveChangesAsync();

        var counterStore = Substitute.For<IApiKeyCounterStore>();
        var observedReasons = new List<RlsElevationReason>();
        var removedKeys = new List<string>();
        counterStore
            .RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                observedReasons.Add(RlsElevationScope.AmbientReason);
                removedKeys.Add(ci.Arg<string>());
                return Task.CompletedTask;
            });

        var job = new ApiKeyQuotaResetJob(
            db,
            counterStore,
            NullLogger<ApiKeyQuotaResetJob>.Instance
        );
        await job.ExecuteAsync(CancellationToken.None);

        observedReasons.Count.Should().Be(2);
        observedReasons.All(r => r == RlsElevationReason.BackgroundJob).Should().BeTrue();
        removedKeys.Any(k => k.Contains(activeA.Id.ToString())).Should().BeTrue();
        removedKeys.Any(k => k.Contains(activeB.Id.ToString())).Should().BeTrue();
        removedKeys.Any(k => k.Contains(deleted.Id.ToString())).Should().BeFalse();
        removedKeys.Any(k => k.Contains(revoked.Id.ToString())).Should().BeFalse();
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task PluginDataCleanupJob_ShouldElevatePreserveSoftDeletedParentsAndDeleteOnlyTrueOrphans()
    {
        using var db = CreatePluginsDb();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var defId = Guid.NewGuid();
        var verId = Guid.NewGuid();
        var activeInstId = Guid.NewGuid();
        var softDeletedInstId = Guid.NewGuid();
        var missingInstId = Guid.NewGuid();

        db.PluginDefinitions.Add(
            new PluginDefinition
            {
                Id = defId,
                Key = "test.plugin",
                Name = "Test Plugin",
                Tier = PluginTier.Tier1,
                Status = PluginStatus.Published,
            }
        );
        db.PluginVersions.Add(
            new PluginVersion
            {
                Id = verId,
                PluginDefinitionId = defId,
                Version = "1.0.0",
                IsLatest = true,
            }
        );
        db.PluginInstallations.AddRange(
            new PluginInstallation
            {
                Id = activeInstId,
                TenantId = tenantA,
                PluginDefinitionId = defId,
                PluginVersionId = verId,
                Status = InstallationStatus.Active,
                IsDeleted = false,
            },
            new PluginInstallation
            {
                Id = softDeletedInstId,
                TenantId = tenantB,
                PluginDefinitionId = defId,
                PluginVersionId = verId,
                Status = InstallationStatus.Disabled,
                IsDeleted = true,
            }
        );
        var activeData = new PluginDataStore
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            PluginInstallationId = activeInstId,
            Namespace = "ns",
            Key = "active",
            ValueJson = "{}",
        };
        var softDeletedParentData = new PluginDataStore
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            PluginInstallationId = softDeletedInstId,
            Namespace = "ns",
            Key = "recoverable",
            ValueJson = "{}",
        };
        var orphanData = new PluginDataStore
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            PluginInstallationId = missingInstId,
            Namespace = "ns",
            Key = "orphan",
            ValueJson = "{}",
        };
        db.PluginDataStores.AddRange(activeData, softDeletedParentData, orphanData);
        await db.SaveChangesAsync();

        var spyScope = new RecordingRlsElevationScope();
        var job = new PluginDataCleanupJob(db, NullLogger<PluginDataCleanupJob>.Instance, spyScope);
        await job.ExecuteAsync(CancellationToken.None);

        spyScope.EnteredReasons.Should().Contain(RlsElevationReason.BackgroundJob);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);

        // BaseDbContext converts RemoveRange on ISoftDeletable into soft-delete (IsDeleted = true).
        var rows = await db
            .PluginDataStores.IgnoreQueryFilters()
            .AsNoTracking()
            .ToDictionaryAsync(d => d.Id, d => d.IsDeleted);
        rows[activeData.Id].Should().BeFalse();
        rows[softDeletedParentData.Id].Should().BeFalse();
        rows[orphanData.Id].Should().BeTrue();
    }

    [Fact]
    public async Task PluginHealthCheckJob_ShouldElevateOnlyForDbReadAndWrite_NotOutboundHttpProbe()
    {
        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            HealthCheckPassing = false,
            ConsecutiveHealthCheckFails = 1,
            LastHealthCheckAt = null,
            PluginDefinition = new PluginDefinition
            {
                Id = Guid.NewGuid(),
                Key = "external.plugin",
                Name = "External Plugin",
                Tier = PluginTier.Tier2,
                BaseUrl = "https://93.184.216.34",
            },
        };

        var repo = Substitute.For<IPluginInstallationRepository>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var httpFactory = Substitute.For<IHttpClientFactory>();
        RlsElevationReason? readReason = null;
        RlsElevationReason? probeReason = null;
        RlsElevationReason? saveReason = null;

        repo.GetActiveTier2ForHealthCheckAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                readReason = RlsElevationScope.AmbientReason;
                return [installation];
            });
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                saveReason = RlsElevationScope.AmbientReason;
                return 1;
            });

        var handler = new RecordingHttpHandler(_ =>
        {
            probeReason = RlsElevationScope.AmbientReason;
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
        });
        httpFactory.CreateClient("PluginHealthCheck").Returns(new HttpClient(handler));

        var job = new PluginHealthCheckJob(
            repo,
            uow,
            httpFactory,
            NullLogger<PluginHealthCheckJob>.Instance,
            Options.Create(
                new PluginHealthCheckOptions { Enabled = true, SimulateDevMocks = false }
            )
        );
        await job.ExecuteAsync(CancellationToken.None);

        readReason.Should().Be(RlsElevationReason.BackgroundJob);
        probeReason.Should().Be(RlsElevationReason.None);
        saveReason.Should().Be(RlsElevationReason.BackgroundJob);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task PluginInstallationRepository_GetActiveTier2ForHealthCheck_ShouldExcludeSoftDeleted_AndRestoreNone()
    {
        using var db = CreatePluginsDb();
        var activeDefId = Guid.NewGuid();
        var deletedDefId = Guid.NewGuid();
        var verId = Guid.NewGuid();
        db.PluginDefinitions.AddRange(
            new PluginDefinition
            {
                Id = activeDefId,
                Key = "active.t2",
                Name = "Active Tier2",
                Tier = PluginTier.Tier2,
                BaseUrl = "https://active.scripe.io",
                IsDeleted = false,
            },
            new PluginDefinition
            {
                Id = deletedDefId,
                Key = "deleted.t2",
                Name = "Deleted Tier2",
                Tier = PluginTier.Tier2,
                BaseUrl = "https://deleted.scripe.io",
                IsDeleted = true,
            }
        );
        db.PluginVersions.Add(
            new PluginVersion
            {
                Id = verId,
                PluginDefinitionId = activeDefId,
                Version = "1.0.0",
                IsLatest = true,
            }
        );
        var validInst = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            PluginDefinitionId = activeDefId,
            PluginVersionId = verId,
            Status = InstallationStatus.Active,
            IsDeleted = false,
        };
        var deletedInst = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            PluginDefinitionId = activeDefId,
            PluginVersionId = verId,
            Status = InstallationStatus.Active,
            IsDeleted = true,
        };
        var deletedDefInst = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            PluginDefinitionId = deletedDefId,
            PluginVersionId = verId,
            Status = InstallationStatus.Active,
            IsDeleted = false,
        };
        db.PluginInstallations.AddRange(validInst, deletedInst, deletedDefInst);
        await db.SaveChangesAsync();

        var repo = new PluginInstallationRepository(db);
        var results = await repo.GetActiveTier2ForHealthCheckAsync();

        results.Select(r => r.Id).Should().Equal(validInst.Id);
        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);
    }

    private sealed class RecordingRlsElevationScope : IRlsElevationScope
    {
        private readonly RlsElevationScope _inner = new();
        public List<RlsElevationReason> EnteredReasons { get; } = [];
        public RlsElevationReason CurrentReason => _inner.CurrentReason;
        public string? CurrentJustification => _inner.CurrentJustification;
        public bool IsElevated => _inner.IsElevated;

        public IDisposable Begin(RlsElevationReason reason, string justification)
        {
            EnteredReasons.Add(reason);
            return _inner.Begin(reason, justification);
        }

        public IDisposable Suppress(string justification) => _inner.Suppress(justification);
    }

    private sealed class RecordingHttpHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
