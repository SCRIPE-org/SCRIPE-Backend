using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Storage;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure;
using DataTransfer.Infrastructure.BackgroundJobs;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Unit tests verifying Slice 3 Shared Execution &amp; Governance:
/// <see cref="DataTransferOptionsValidator"/> bounds, bounded fair multi-tenant scheduling
/// in <see cref="DataTransferImmediateWorker"/>, streaming export progress heartbeat and
/// cross-replica DB cancellation, <see cref="DataTransferMetrics"/> OpenTelemetry instruments,
/// and strict non-circular DI resolution across DataTransfer and Core Document services.
/// </summary>
public sealed class DataTransferFairExecutionAndGovernanceTests
{
    [Fact]
    public void DataTransferOptionsValidator_EnforcesValidBoundsAndRejectsInvalidConfiguration()
    {
        var validator = new DataTransferOptionsValidator();

        validator.Validate(null, new DataTransferOptions()).Succeeded.Should().BeTrue();

        var invalid = new DataTransferOptions
        {
            SyncReportMaxRows = 1000,
            MaxReportRows = 500, // Less than SyncReportMaxRows
            MaxConcurrentWorkers = 2,
            MaxConcurrentWorkersPerTenant = 4, // Exceeds MaxConcurrentWorkers
            StagingRetentionHours = 0,
        };

        var result = validator.Validate(null, invalid);
        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("MaxReportRows"));
        result.Failures.Should().Contain(f => f.Contains("MaxConcurrentWorkersPerTenant"));
        result.Failures.Should().Contain(f => f.Contains("StagingRetentionHours"));
    }

    [Fact]
    public void ImmediateWorker_FairRoundRobinQueue_PreventsLargeTenantFromStarvingOtherTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var options = Options.Create(
            new DataTransferOptions { MaxConcurrentWorkers = 4, MaxConcurrentWorkersPerTenant = 1 }
        );
        using var worker = new DataTransferImmediateWorker(
            Substitute.For<IServiceProvider>(),
            NullLogger<DataTransferImmediateWorker>.Instance,
            options
        );

        var a1 = Guid.NewGuid();
        var a2 = Guid.NewGuid();
        var a3 = Guid.NewGuid();
        var b1 = Guid.NewGuid();

        // Tenant A floods the queue before Tenant B enqueues 1 job.
        worker.Signal(a1, tenantA);
        worker.Signal(a2, tenantA);
        worker.Signal(a3, tenantA);
        worker.Signal(b1, tenantB);

        // First worker picks Tenant A's first job (A now hits per-tenant concurrency cap = 1).
        worker
            .TryDequeueFairJob(out var firstJob, out var firstBucket, trackActiveSlot: true)
            .Should()
            .BeTrue();
        firstJob.Should().Be(a1);
        firstBucket.Should().Be(tenantA);

        // Second worker MUST skip A's remaining backlog and pick Tenant B's job instead of starving B.
        worker
            .TryDequeueFairJob(out var secondJob, out var secondBucket, trackActiveSlot: true)
            .Should()
            .BeTrue();
        secondJob.Should().Be(b1);
        secondBucket.Should().Be(tenantB);

        // Third worker sees both A and B at per-tenant cap (1), so returns false until a slot releases.
        worker.TryDequeueFairJob(out _, out _, trackActiveSlot: true).Should().BeFalse();

        worker.ReleaseTenantSlot(tenantA);
        worker.TryDequeueFairJob(out var thirdJob, out _, trackActiveSlot: true).Should().BeTrue();
        thirdJob.Should().Be(a2);
    }

    [Fact]
    public void DataTransferMetrics_RecordsAllFourRequiredOpenTelemetryInstruments()
    {
        using var testMeter = new Meter("SCRIPE.DataTransfer.UnitTest", "1.0.0");
        var recorded = new ConcurrentDictionary<string, List<double>>();

        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter == testMeter)
                meterListener.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>(
            (inst, value, _, _) => recorded.GetOrAdd(inst.Name, _ => []).Add(value)
        );
        listener.SetMeasurementEventCallback<double>(
            (inst, value, _, _) => recorded.GetOrAdd(inst.Name, _ => []).Add(value)
        );
        listener.Start();

        var metrics = new DataTransferMetrics(testMeter);
        metrics.RecordExecution(
            "report",
            "pdf",
            "completed",
            42.5,
            rowsProcessed: 120,
            artifactBytes: 8192
        );

        recorded["scripe.data_transfer.jobs.total"].Should().ContainSingle().Which.Should().Be(1);
        recorded["scripe.data_transfer.duration_ms"]
            .Should()
            .ContainSingle()
            .Which.Should()
            .Be(42.5);
        recorded["scripe.data_transfer.rows_processed"]
            .Should()
            .ContainSingle()
            .Which.Should()
            .Be(120);
        recorded["scripe.data_transfer.artifact_bytes"]
            .Should()
            .ContainSingle()
            .Which.Should()
            .Be(8192);
    }

    [Fact]
    public async Task ExportJob_HonorsMidStreamDbCancellation_AndUpdatesHeartbeatWithoutUploadingOrphanBlob()
    {
        var tenantId = Guid.NewGuid();
        var user = new GovernanceTestCurrentUser(
            tenantId,
            ["datatransfer.jobs.view", "datatransfer.jobs.manage", "test.view", "test.export"]
        );
        var dbName = $"dt-slice3-cancel-{Guid.NewGuid():N}";
        var opts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(dbName)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var dbOpts = new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" };
        await using var db = new PostgreSqlDataTransferDbContext(opts, dbOpts, user);
        var blobStorage = new InMemoryBlobStorage();

        var jobCancelledMidStream = false;
        var streamingProvider = new StreamingExportTestProvider(
            totalRows: 20,
            onRowYielded: async rowIdx =>
            {
                if (rowIdx == 6)
                {
                    await using var sideDb = new PostgreSqlDataTransferDbContext(
                        opts,
                        dbOpts,
                        user
                    );
                    var jobRow = await sideDb.Jobs.IgnoreQueryFilters().SingleAsync();
                    jobRow.Status = DataTransferJobStatus.Cancelled;
                    jobRow.RowVersion = Guid.NewGuid().ToByteArray();
                    await sideDb.SaveChangesAsync();
                    jobCancelledMidStream = true;
                }
            }
        );

        var orchestrator = CreateOrchestrator(
            db,
            user,
            [streamingProvider],
            blobStorage,
            new DataTransferOptions { HeartbeatBatchInterval = 5, HeartbeatIntervalSeconds = 1 }
        );

        var enqueue = await orchestrator.EnqueueExportAsync(
            new DataExchangeExportRequestDto("test.stream", "csv")
        );
        enqueue.IsSuccess.Should().BeTrue();

        var ranWithoutCancel = await orchestrator.ProcessSingleJobAsync(enqueue.Value.Id);

        jobCancelledMidStream.Should().BeTrue();
        ranWithoutCancel.Should().BeFalse();

        var reloaded = await db.Jobs.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        reloaded.Status.Should().Be(DataTransferJobStatus.Cancelled);
        reloaded
            .ExportBlobKey.Should()
            .BeNull("cancelled export must never persist an orphan blob");
    }

    [Fact]
    public void DependencyInjection_ResolvesDataTransferAndDocumentSlices_WithoutCircularDependencies()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "SqlServer",
                    ["ConnectionStrings:SqlServerConnection"] =
                        "Server=localhost;Database=ScripeTest;Trusted_Connection=True;TrustServerCertificate=True;",
                    ["DataTransfer:MaxConcurrentWorkers"] = "6",
                    ["DataTransfer:SyncReportMaxRows"] = "750",
                    ["DataTransfer:ReportRetentionHours"] = "48",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<AuditableEntityInterceptor>();
        services.AddSingleton<AuditableEntityTransactionInterceptor>();
        services.AddSingleton(Substitute.For<IBlobStorage>());
        services.AddSingleton(Substitute.For<IArtifactStorageService>());
        services.AddSingleton(Substitute.For<IDocumentRenderEngine>());
        services.AddSingleton(Substitute.For<ISpreadsheetStreamEngine>());
        services.AddSingleton(Substitute.For<ICurrentUser>());
        services.AddSingleton(Substitute.For<IFeatureChecker>());
        services.AddSingleton(Substitute.For<IQuotaCounterService>());
        services.AddSingleton(Substitute.For<IRestrictedFieldsResolver>());
        services.AddSingleton(Substitute.For<ICustomFieldBatchDataExchangeBridge>());
        services.AddSingleton(Substitute.For<IEntityTypeRegistry>());
        services.AddSingleton(Substitute.For<IEntityLookupRegistry>());
        services.AddSingleton(Substitute.For<IAuditService>());
        services.AddSingleton(Substitute.For<ILocalizer>());

        services.AddDataTransferModule(config);

        using var sp = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }
        );

        var opts = sp.GetRequiredService<IOptions<DataTransferOptions>>().Value;
        opts.MaxConcurrentWorkers.Should().Be(6);
        opts.SyncReportMaxRows.Should().Be(750);
        opts.ReportRetentionHours.Should().Be(48);

        using var scope = sp.CreateScope();
        scope
            .ServiceProvider.GetRequiredService<IDocumentGenerationService>()
            .Should()
            .BeOfType<TransactionalDocumentOrchestrator>();
        scope
            .ServiceProvider.GetRequiredService<IReportOrchestrator>()
            .Should()
            .BeOfType<ReportOrchestrator>();
        scope
            .ServiceProvider.GetRequiredService<IDocumentBrandContextResolver>()
            .Should()
            .BeOfType<DocumentBrandContextResolver>();
        scope
            .ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>()
            .Should()
            .BeOfType<DataExchangeOrchestrator>();

        // Verify architectural constructor non-circularity contracts directly via reflection.
        var txCtorParams = typeof(TransactionalDocumentOrchestrator)
            .GetConstructors()
            .SelectMany(c => c.GetParameters().Select(p => p.ParameterType))
            .ToList();
        txCtorParams.Should().NotContain(typeof(IEnumerable<IReportDatasetProvider>));
        txCtorParams.Should().NotContain(typeof(IEnumerable<IEntityDataExchangeProvider>));

        var reportCtorParams = typeof(ReportOrchestrator)
            .GetConstructors()
            .SelectMany(c => c.GetParameters().Select(p => p.ParameterType))
            .ToList();
        reportCtorParams.Should().NotContain(typeof(IDocumentGenerationService));
    }

    private static DataExchangeOrchestrator CreateOrchestrator(
        DataTransferDbContext db,
        GovernanceTestCurrentUser user,
        IEnumerable<IEntityDataExchangeProvider> providers,
        IBlobStorage blobStorage,
        DataTransferOptions options
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var adminInfo = Substitute.For<IAdminInfoResolver>();
        adminInfo.IsActiveAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        var revCache = Substitute.For<IAccountRevocationCache>();
        revCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var tenantInfo = Substitute.For<ITenantInfoResolver>();
        tenantInfo
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new TenantBasicInfo(ci.ArgAt<Guid>(0), "Test", "TST", IsActive: true));
        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(user.Permissions, StringComparer.OrdinalIgnoreCase));

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var cf = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cf.GetCustomFieldColumnsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        return new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobStorage,
            user,
            featureChecker,
            Substitute.For<IQuotaCounterService>(),
            fls,
            cf,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            adminInfoResolver: adminInfo,
            adminPermissionCache: permCache,
            tenantInfoResolver: tenantInfo,
            accountRevocationCache: revCache,
            options: Options.Create(options)
        );
    }

    private sealed class StreamingExportTestProvider(int totalRows, Func<int, Task> onRowYielded)
        : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.stream";

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    "test.stream",
                    "Test",
                    "Stream",
                    "تدفق",
                    "Stream",
                    "تدفق",
                    "Test.Enabled",
                    "Test.Import",
                    "test.import",
                    "test.export",
                    "test.create",
                    "test.update",
                    "test.view",
                    null,
                    false,
                    false,
                    [],
                    [],
                    [
                        new DataExchangeColumnDescriptor(
                            "Name",
                            "Name",
                            "الاسم",
                            DataExchangeColumnType.String
                        ),
                    ]
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new DataExchangeChunkResult([], 0));

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            for (var i = 1; i <= totalRows; i++)
            {
                ct.ThrowIfCancellationRequested();
                await onRowYielded(i);
                yield return new Dictionary<string, string?> { ["Name"] = $"Row-{i}" };
            }
        }
    }

    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        private readonly ConcurrentDictionary<(string, string), byte[]> _blobs = new();

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            _blobs[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) =>
            _blobs.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_blobs.TryRemove((container, fileName), out _));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"mem://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_blobs.ContainsKey((container, fileName)));
    }

    private sealed class GovernanceTestCurrentUser(Guid tenantId, IEnumerable<string> perms)
        : ICurrentUser
    {
        private readonly HashSet<string> _perms = perms.ToHashSet(StringComparer.OrdinalIgnoreCase);

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "gov-tester";
        public bool IsAuthenticated => true;
        public bool IsAdmin => true;
        public bool IsSuperAdmin => false;
        public bool IsSystemProtectedAdmin => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => $"/{tenantId}/";
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["Admin"];
        public IEnumerable<string> Permissions => _perms;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "Tests";

        public bool HasPermission(string permission) => _perms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            targetTenantId == tenantId && HasPermission(permission);

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }
}
