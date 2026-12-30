using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using CustomFields.Infrastructure.Providers;
using CustomFields.Infrastructure.Services;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.BackgroundJobs;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace DataTransfer.Application.Tests;

public sealed partial class EnterpriseHardeningSlicesTests
{
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Regex SixtyFourHexRegex = MyRegex();
    private static readonly NonCachingMemoryCache SharedNoOpCache = new();

    // =========================================================================
    // SLICE 2: Topological Sort Cycle & Missing-Parent Rejection
    // =========================================================================

    [Fact]
    public void TryTopologicalSortSheets_DirectAndIndirectCycles_ReturnsCycleFailure()
    {
        var twoNodeDescriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["crm.alpha"] = CreateMinimalDescriptor("crm.alpha", ["crm.beta"]),
            ["crm.beta"] = CreateMinimalDescriptor("crm.beta", ["crm.alpha"]),
        };

        var twoNodeSheets = new[] { "crm.alpha", "crm.beta" };
        var twoNodeResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            twoNodeSheets,
            k => k,
            twoNodeDescriptors,
            k => k
        );

        twoNodeResult.IsFailure.Should().BeTrue();
        twoNodeResult.Error.Code.Should().Be("DATA_EXCHANGE_DEPENDENCY_CYCLE");

        var threeNodeDescriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["mod.a"] = CreateMinimalDescriptor("mod.a", ["mod.c"]),
            ["mod.b"] = CreateMinimalDescriptor("mod.b", ["mod.a"]),
            ["mod.c"] = CreateMinimalDescriptor("mod.c", ["mod.b"]),
        };

        var threeNodeResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            ["mod.b", "mod.c", "mod.a"],
            k => k,
            threeNodeDescriptors,
            k => k
        );

        threeNodeResult.IsFailure.Should().BeTrue();
        threeNodeResult.Error.Code.Should().Be("DATA_EXCHANGE_DEPENDENCY_CYCLE");
    }

    [Fact]
    public void TryTopologicalSortSheets_MissingParentSheet_ReturnsMissingParentFailure_AndAcyclicSortsParentFirst()
    {
        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["crm.root"] = CreateMinimalDescriptor("crm.root", []),
            ["crm.child"] = CreateMinimalDescriptor("crm.child", ["crm.root"]),
            ["crm.grandchild"] = CreateMinimalDescriptor("crm.grandchild", ["crm.child"]),
        };

        var missingParentResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            ["crm.child", "crm.grandchild"],
            k => k,
            descriptors,
            k => k,
            getMappings: k =>
                k == "crm.child" ? [new DataExchangeColumnMapping("@sheet:crm.root", "Name")] : []
        );

        missingParentResult.IsFailure.Should().BeTrue();
        missingParentResult.Error.Code.Should().Be("DATA_EXCHANGE_MISSING_PARENT_SHEET");

        var acyclicResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            ["crm.grandchild", "crm.child", "crm.root"],
            k => k,
            descriptors,
            k => k
        );

        acyclicResult.IsSuccess.Should().BeTrue();
        acyclicResult.Value.Should().Equal("crm.root", "crm.child", "crm.grandchild");
    }

    // =========================================================================
    // SLICE 3: Intra-Workbook Duplicates, ExternalKey Conflict, Chunk Atomicity & Index
    // =========================================================================

    [Fact]
    public async Task ExecuteImport_DuplicateExternalKeyInWorkbook_RejectsSecondOccurrence()
    {
        var tenantId = Guid.NewGuid();
        var provider = new DeterministicPlayerProvider();
        var dbName = Guid.NewGuid().ToString("N");
        var (orchestrator, db, blobStorage, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider]
        );

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["EXT-DUP-1", "Player First", "first@club.test"],
                ["ext-dup-1", "Player Second Duplicate", "second@club.test"],
                ["EXT-UNIQUE-2", "Player Unique", "unique@club.test"],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "dup-ext.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var execute = await orchestrator.ExecuteImportAsync(
            CreateExecuteRequest(
                inspect.Value.UploadId,
                "dup-ext.xlsx",
                DataExchangeImportMode.Upsert
            )
        );
        execute.IsSuccess.Should().BeTrue();
        execute.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        execute.Value.CommittedRows.Should().Be(2);
        execute.Value.RejectedRows.Should().Be(1);
        execute.Value.HasRejectedWorkbook.Should().BeTrue();

        var errorCodes = await ReadRejectedErrorCodesAsync(db, blobStorage, execute.Value.JobId);
        errorCodes.Should().ContainSingle().Which.Should().Be("DUPLICATE_EXTERNAL_KEY_IN_WORKBOOK");
    }

    [Fact]
    public async Task ExecuteImport_DuplicateCompositeNaturalKeyInWorkbook_RejectsSecondOccurrence()
    {
        var tenantId = Guid.NewGuid();
        var provider = new DeterministicPlayerProvider();
        var dbName = Guid.NewGuid().ToString("N");
        var (orchestrator, db, blobStorage, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider]
        );

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["FullName", "Email"],
            [
                ["Hassan Ali", "duplicate@club.test"],
                ["Hassan Ali Second", "DUPLICATE@club.test"],
                ["Tarek Said", "unique@club.test"],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "dup-nat.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "dup-nat.xlsx",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: [new("FullName", "FullName"), new("Email", "Email")],
                SheetMappings: null
            )
        );

        execute.IsSuccess.Should().BeTrue();
        execute.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        execute.Value.CommittedRows.Should().Be(2);
        execute.Value.RejectedRows.Should().Be(1);

        var errorCodes = await ReadRejectedErrorCodesAsync(db, blobStorage, execute.Value.JobId);
        errorCodes.Should().ContainSingle().Which.Should().Be("DUPLICATE_NATURAL_KEY_IN_WORKBOOK");
    }

    [Fact]
    public async Task ExecuteImport_InsertModeWithExistingExternalKeyMappedToDifferentEntity_RejectsExternalKeyConflict()
    {
        var tenantId = Guid.NewGuid();
        var entityA = Guid.NewGuid();
        var entityB = Guid.NewGuid();

        var provider = new DeterministicPlayerProvider(_ => entityA);
        var dbName = Guid.NewGuid().ToString("N");
        var blobStorage = new HardeningBlobStorage();

        var (orch1, db1, _, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider],
            sharedBlobs: blobStorage
        );
        using (
            var xlsx1 = BuildSingleSheetXlsx(
                "Data",
                ["ExternalKey", "FullName", "Email"],
                [
                    ["EXT-900", "First Player", "first@club.test"],
                ]
            )
        )
        {
            var inspect1 = await orch1.InspectUploadAsync(
                "test.player",
                xlsx1,
                "first.xlsx",
                multiSheet: false
            );
            inspect1.IsSuccess.Should().BeTrue();
            var exec1 = await orch1.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect1.Value.UploadId,
                    "first.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec1.IsSuccess.Should().BeTrue();
            exec1.Value.CommittedRows.Should().Be(1);
        }

        // Second Insert import resolves ExternalKey EXT-900 to a different entity Guid (entityB) -> EXTERNAL_KEY_CONFLICT
        provider.SetIdFactory(_ => entityB);
        var (orch2, db2, _, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider],
            sharedBlobs: blobStorage
        );
        using var xlsx2 = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["EXT-900", "Colliding Player", "collide@club.test"],
            ]
        );
        var inspect2 = await orch2.InspectUploadAsync(
            "test.player",
            xlsx2,
            "second.xlsx",
            multiSheet: false
        );
        inspect2.IsSuccess.Should().BeTrue();

        var exec2 = await orch2.ExecuteImportAsync(
            CreateExecuteRequest(
                inspect2.Value.UploadId,
                "second.xlsx",
                DataExchangeImportMode.Insert
            )
        );
        exec2.IsSuccess.Should().BeTrue();
        exec2.Value.RejectedRows.Should().Be(1);
        exec2.Value.HasRejectedWorkbook.Should().BeTrue();

        var errorCodes = await ReadRejectedErrorCodesAsync(db2, blobStorage, exec2.Value.JobId);
        errorCodes.Should().ContainSingle().Which.Should().Be("EXTERNAL_KEY_CONFLICT");

        var preservedMap = await db2
            .ExternalLegacyKeyMaps.IgnoreQueryFilters()
            .SingleAsync(m =>
                m.TenantId == tenantId && m.EntityKey == "test.player" && m.ExternalKey == "EXT-900"
            );
        preservedMap.InternalEntityId.Should().Be(entityA);
    }

    [Fact]
    public async Task ExecuteImport_MultiChunkFailureOnChunk2_PersistsChunk1ExternalLegacyKeyMapsAtomically_AndStampsModifiedAt()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var sharedBlobs = new HardeningBlobStorage();

        DateTime? observedChunk1ModifiedAt = null;
        var observedChunk1MapCount = 0;

        var provider = new DeterministicPlayerProvider();
        provider.OnBeforeChunk = (chunkIndex, _) =>
        {
            if (chunkIndex == 2)
            {
                using var probeDb = CreateDataTransferDb(
                    dbName,
                    new HardeningCurrentUser(tenantId)
                );
                var currentJob = probeDb.Jobs.AsNoTracking().Single();
                observedChunk1ModifiedAt = currentJob.ModifiedAt;
                observedChunk1MapCount = probeDb.ExternalLegacyKeyMaps.IgnoreQueryFilters().Count();
                throw new InvalidOperationException(
                    "Simulated Chunk 2 transient crash after Chunk 1 commit."
                );
            }
        };

        var (tenantOrch, tenantDb, _, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider],
            sharedBlobs: sharedBlobs
        );
        var rows260 = Enumerable
            .Range(1, 260)
            .Select(i => (IReadOnlyList<string>)[$"EXT-{i:D3}", $"Player {i}", $"p{i}@club.test"])
            .ToList();

        Guid jobId;
        using (
            var xlsx = BuildSingleSheetXlsx("Data", ["ExternalKey", "FullName", "Email"], rows260)
        )
        {
            var inspect = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx,
                "multi-chunk.xlsx",
                multiSheet: false
            );
            inspect.IsSuccess.Should().BeTrue();

            var exec = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect.Value.UploadId,
                    "multi-chunk.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec.IsSuccess.Should().BeTrue();
            exec.Value.ExecutedSynchronously.Should().BeFalse();
            jobId = exec.Value.JobId;
        }

        var (workerOrch, _, _, _) = BuildOrchestrator(
            dbName,
            new HardeningUnauthenticatedUser(),
            [provider],
            sharedBlobs: sharedBlobs
        );
        var ran = await workerOrch.ProcessSingleJobAsync(jobId);
        ran.Should().BeFalse();

        observedChunk1ModifiedAt.Should().NotBeNull();
        observedChunk1ModifiedAt!
            .Value.Should()
            .BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        observedChunk1MapCount.Should().Be(250);

        tenantDb.ChangeTracker.Clear();
        var failedJob = await tenantDb.Jobs.IgnoreQueryFilters().FirstAsync(j => j.Id == jobId);
        failedJob.Status.Should().Be(DataTransferJobStatus.Failed);
        var persistedMapsCount = await tenantDb
            .ExternalLegacyKeyMaps.IgnoreQueryFilters()
            .CountAsync(m => m.TenantId == tenantId && m.EntityKey == "test.player");
        persistedMapsCount.Should().Be(250);
    }

    [Fact]
    public void ExternalLegacyKeyMapConfiguration_DefinesUniqueIndexOnTenantEntityAndExternalKey()
    {
        using var db = CreateDataTransferDb(
            Guid.NewGuid().ToString("N"),
            new HardeningCurrentUser(Guid.NewGuid())
        );
        var entityType = db.Model.FindEntityType(typeof(ExternalLegacyKeyMap));
        entityType.Should().NotBeNull();

        var uniqueIndexes = entityType!.GetIndexes().Where(idx => idx.IsUnique).ToList();
        uniqueIndexes
            .Should()
            .Contain(idx =>
                idx.Properties.Select(p => p.Name)
                    .SequenceEqual(new[] { "TenantId", "EntityKey", "ExternalKey" })
            );
    }

    // =========================================================================
    // SLICE 6: ImmediateWorker IsJobActive, Concurrency Guard & Orphan Sweep
    // =========================================================================

    [Fact]
    public void ImmediateWorker_RegisterAndUnregisterJob_TracksIsJobActiveAndCancellationTokenSignal()
    {
        var worker = new DataTransferImmediateWorker(
            Substitute.For<IServiceProvider>(),
            NullLogger<DataTransferImmediateWorker>.Instance
        );
        var jobId = Guid.NewGuid();

        worker.IsJobActive(jobId).Should().BeFalse();

        var linkedCt = worker.RegisterJob(jobId, CancellationToken.None);
        worker.IsJobActive(jobId).Should().BeTrue();
        linkedCt.IsCancellationRequested.Should().BeFalse();

        worker.RequestCancel(jobId).Should().BeTrue();
        linkedCt.IsCancellationRequested.Should().BeTrue();

        worker.UnregisterJob(jobId);
        worker.IsJobActive(jobId).Should().BeFalse();
        worker.RequestCancel(jobId).Should().BeFalse();
    }

    [Fact]
    public async Task ProcessPendingJobsAsync_OrphanedRunningJobsOver10Minutes_FailsInactiveOrphanAndReconcilesLeases_WhileSkippingActiveAndFreshJobs()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var immediateWorker = new DataTransferImmediateWorker(
            Substitute.For<IServiceProvider>(),
            NullLogger<DataTransferImmediateWorker>.Instance
        );

        var (workerOrch, db, _, _) = BuildOrchestrator(
            dbName,
            new HardeningUnauthenticatedUser(),
            [new DeterministicPlayerProvider()],
            quotaCounter: quotaCounter,
            cancellationRegistry: immediateWorker
        );

        var inactiveOrphanId = Guid.NewGuid();
        var orphanLeaseId = Guid.NewGuid();
        var activeLongRunningId = Guid.NewGuid();
        var activeLeaseId = Guid.NewGuid();
        var freshRunningId = Guid.NewGuid();
        var freshLeaseId = Guid.NewGuid();

        db.Jobs.AddRange(
            new DataTransferJob
            {
                Id = inactiveOrphanId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-20),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-15),
                QuotaResourceType = "Players",
                QuotaLeaseId = orphanLeaseId,
                ReservedQuotaSlots = 20,
                CreatedRows = 6,
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = activeLongRunningId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-30),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-25),
                QuotaResourceType = "Players",
                QuotaLeaseId = activeLeaseId,
                ReservedQuotaSlots = 15,
                CreatedRows = 3,
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = freshRunningId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-3),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-2),
                QuotaResourceType = "Players",
                QuotaLeaseId = freshLeaseId,
                ReservedQuotaSlots = 10,
                CreatedRows = 1,
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await db.SaveChangesAsync();

        // Register only activeLongRunningId as actively executing on this instance
        immediateWorker.RegisterJob(activeLongRunningId, CancellationToken.None);

        var processed = await workerOrch.ProcessPendingJobsAsync();
        processed.Should().Be(0);

        db.ChangeTracker.Clear();
        var reloadedOrphan = await db
            .Jobs.IgnoreQueryFilters()
            .FirstAsync(j => j.Id == inactiveOrphanId);
        var reloadedActive = await db
            .Jobs.IgnoreQueryFilters()
            .FirstAsync(j => j.Id == activeLongRunningId);
        var reloadedFresh = await db
            .Jobs.IgnoreQueryFilters()
            .FirstAsync(j => j.Id == freshRunningId);

        reloadedOrphan.Status.Should().Be(DataTransferJobStatus.Failed);
        reloadedOrphan.CompletedAtUtc.Should().NotBeNull();
        reloadedOrphan.ErrorSummary.Should().NotBeNullOrWhiteSpace();

        reloadedActive.Status.Should().Be(DataTransferJobStatus.Running);
        reloadedActive.CompletedAtUtc.Should().BeNull();

        reloadedFresh.Status.Should().Be(DataTransferJobStatus.Running);
        reloadedFresh.CompletedAtUtc.Should().BeNull();

        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(orphanLeaseId, 6, Arg.Any<CancellationToken>());
        await quotaCounter
            .DidNotReceive()
            .ReconcileReservationLeaseAsync(
                activeLeaseId,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .DidNotReceive()
            .ReconcileReservationLeaseAsync(
                freshLeaseId,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );

        immediateWorker.UnregisterJob(activeLongRunningId);
    }

    [Fact]
    public async Task TrySaveJobMutationAsync_ExpectedPreMutationStatusClaimGuard_PreventsCancelledJobExecutionAndOverwrite()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var sharedBlobs = new HardeningBlobStorage();
        var provider = new DeterministicPlayerProvider();

        // Scenario A: Cancelled before worker attempts Queued -> Running claim
        var (tenantOrch, tenantDb, _, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider],
            sharedBlobs: sharedBlobs
        );
        var rows260 = Enumerable
            .Range(1, 260)
            .Select(i =>
                (IReadOnlyList<string>)[$"CLAIM-{i:D3}", $"Player {i}", $"claim{i}@club.test"]
            )
            .ToList();

        Guid cancelledBeforeClaimId;
        using (
            var xlsx = BuildSingleSheetXlsx("Data", ["ExternalKey", "FullName", "Email"], rows260)
        )
        {
            var inspect = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx,
                "claim-guard.xlsx",
                multiSheet: false
            );
            inspect.IsSuccess.Should().BeTrue();
            var exec = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect.Value.UploadId,
                    "claim-guard.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec.IsSuccess.Should().BeTrue();
            cancelledBeforeClaimId = exec.Value.JobId;
        }

        var cancelRes = await tenantOrch.CancelJobAsync(cancelledBeforeClaimId);
        cancelRes.IsSuccess.Should().BeTrue();
        cancelRes.Value.Status.Should().Be(DataTransferJobStatus.Cancelled);

        var (workerOrch, _, _, _) = BuildOrchestrator(
            dbName,
            new HardeningUnauthenticatedUser(),
            [provider],
            sharedBlobs: sharedBlobs
        );
        var ranCancelled = await workerOrch.ProcessSingleJobAsync(cancelledBeforeClaimId);
        ranCancelled.Should().BeFalse();
        provider.ExecutedChunks.Should().Be(0);

        tenantDb.ChangeTracker.Clear();
        var stayedCancelled = await tenantDb.Jobs.FirstAsync(j => j.Id == cancelledBeforeClaimId);
        stayedCancelled.Status.Should().Be(DataTransferJobStatus.Cancelled);

        // Scenario B: Concurrent cancellation mid-execution during Chunk 1 prevents terminal Completed overwrite
        Guid raceJobId;
        using (
            var xlsx2 = BuildSingleSheetXlsx("Data", ["ExternalKey", "FullName", "Email"], rows260)
        )
        {
            var inspect2 = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx2,
                "race-guard.xlsx",
                multiSheet: false
            );
            inspect2.IsSuccess.Should().BeTrue();
            var exec2 = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect2.Value.UploadId,
                    "race-guard.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec2.IsSuccess.Should().BeTrue();
            raceJobId = exec2.Value.JobId;
        }

        provider.OnBeforeChunk = (chunkIdx, _) =>
        {
            if (chunkIdx == 1)
            {
                using var sideDb = CreateDataTransferDb(dbName, new HardeningCurrentUser(tenantId));
                var job = sideDb.Jobs.First(j => j.Id == raceJobId);
                job.Status = DataTransferJobStatus.Cancelled;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.RowVersion = Guid.NewGuid().ToByteArray();
                sideDb.SaveChanges();
            }
        };

        var ranRace = await workerOrch.ProcessSingleJobAsync(raceJobId);
        ranRace.Should().BeFalse();

        tenantDb.ChangeTracker.Clear();
        var postRace = await tenantDb.Jobs.FirstAsync(j => j.Id == raceJobId);
        postRace.Status.Should().Be(DataTransferJobStatus.Cancelled);
        provider.ExecutedChunks.Should().Be(1);
    }

    // =========================================================================
    // SLICE 7 & #228: Schema Fingerprint & Structured SchemaWarnings DTOs
    // =========================================================================

    [Fact]
    public async Task ComputeSchemaFingerprint_AndTemplateMetaSheetRoundtrip_IsDeterministicAndDetectsSchemaChanges()
    {
        var tenantId = Guid.NewGuid();
        var provider = new DeterministicPlayerProvider();
        var descriptor = await provider.GetDescriptorAsync(tenantId);
        var (orchestrator, _, _, _) = BuildOrchestrator(
            Guid.NewGuid().ToString("N"),
            new HardeningCurrentUser(tenantId),
            [provider]
        );

        var expectedFp = SpreadsheetStreamEngine.ComputeSchemaFingerprint(descriptor.Columns);
        expectedFp.Should().MatchRegex("^[0-9a-f]{64}$", TimeSpan.FromSeconds(1));
        SpreadsheetStreamEngine
            .ComputeSchemaFingerprint(descriptor.Columns)
            .Should()
            .Be(expectedFp);

        var modifiedColumns = descriptor
            .Columns.Concat([
                new DataExchangeColumnDescriptor(
                    "ExtraField",
                    "Extra Field",
                    "حقل إضافي",
                    DataExchangeColumnType.String
                ),
            ])
            .ToList();
        SpreadsheetStreamEngine
            .ComputeSchemaFingerprint(modifiedColumns)
            .Should()
            .NotBe(expectedFp);

        var templateResult = await orchestrator.GenerateTemplateAsync(
            "test.player",
            "xlsx",
            "en",
            multiSheet: false,
            entityKeys: null
        );
        templateResult.IsSuccess.Should().BeTrue();

        using var ms = new MemoryStream(templateResult.Value.Bytes);
        using var wb = new XLWorkbook(ms);
        var metaSheet = wb.Worksheets.Worksheet("_scripe_meta");
        metaSheet.Visibility.Should().Be(XLWorksheetVisibility.VeryHidden);
        metaSheet.Cell(1, 4).GetString().Should().Be("SchemaFingerprint");
        metaSheet.Cell(2, 2).GetString().Should().Be("test.player");
        metaSheet.Cell(2, 4).GetString().Should().Be(expectedFp);
    }

    [Fact]
    public async Task InspectUploadAsync_EmitsAll4StructuredSchemaWarningCodes_WithZeroRawProseAndZeroHashes()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var provider = new DeterministicPlayerProvider();
        var (orchestrator, db, _, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider]
        );

        // Seed default preset with corrupt JSON to verify PRESET_INVALID_JSON first
        var corruptPreset = new SavedMappingPreset
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityKey = "test.player",
            Name = "Corrupt JSON Preset",
            ImportMode = "Upsert",
            MappingJson = "{not-valid-json",
            IsDefault = true,
        };
        db.MappingPresets.Add(corruptPreset);
        await db.SaveChangesAsync();

        // Generate real template, mutate _scripe_meta col 4 to trigger TEMPLATE_FINGERPRINT_DRIFT, and add a row
        var templateResult = await orchestrator.GenerateTemplateAsync(
            "test.player",
            "xlsx",
            "en",
            multiSheet: false,
            entityKeys: null
        );
        templateResult.IsSuccess.Should().BeTrue();

        const string staleFakeSha =
            "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff";
        string validSourceHeader;
        using var driftedMs = new MemoryStream();
        using (var srcMs = new MemoryStream(templateResult.Value.Bytes))
        using (var wb = new XLWorkbook(srcMs))
        {
            var meta = wb.Worksheets.Worksheet("_scripe_meta");
            meta.Cell(2, 4).Value = staleFakeSha;

            var dataSheet = wb.Worksheets.First(w =>
                !w.Name.StartsWith("_scripe_", StringComparison.OrdinalIgnoreCase)
                && w.Name != "Field Guide"
            );
            validSourceHeader = dataSheet.Cell(1, 2).GetString();
            dataSheet.Cell(2, 1).Value = "P-100";
            dataSheet.Cell(2, 2).Value = "Samir Ali";
            dataSheet.Cell(2, 3).Value = "samir@club.test";
            wb.SaveAs(driftedMs);
        }
        driftedMs.Position = 0;

        var inspectResult1 = await orchestrator.InspectUploadAsync(
            "test.player",
            driftedMs,
            "drifted-template.xlsx",
            multiSheet: false
        );
        inspectResult1.IsSuccess.Should().BeTrue();

        var sheet1 = inspectResult1.Value.Sheets.Should().ContainSingle().Subject;
        var warnings1 = sheet1.SchemaWarnings;
        warnings1.Should().NotBeNull();
        warnings1!
            .Select(w => w.Code)
            .Should()
            .Contain(["TEMPLATE_FINGERPRINT_DRIFT", "PRESET_INVALID_JSON"]);

        var invalidJsonWarning = warnings1!.Single(w => w.Code == "PRESET_INVALID_JSON");
        invalidJsonWarning.PresetName.Should().Be("Corrupt JSON Preset");

        // Switch default preset to valid JSON containing both a stale target field and a missing source header
        corruptPreset.IsDefault = false;
        db.MappingPresets.Add(
            new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityKey = "test.player",
                Name = "Stale And Missing Preset",
                ImportMode = "Upsert",
                MappingJson = JsonSerializer.Serialize(
                    new[]
                    {
                        new DataExchangeColumnMapping(validSourceHeader, "LegacyRemovedField"),
                        new DataExchangeColumnMapping("MissingSourceHeaderCol", "FullName"),
                    },
                    WebJsonOptions
                ),
                IsDefault = true,
            }
        );
        await db.SaveChangesAsync();

        driftedMs.Position = 0;
        var inspectResult2 = await orchestrator.InspectUploadAsync(
            "test.player",
            driftedMs,
            "drifted-template.xlsx",
            multiSheet: false
        );
        inspectResult2.IsSuccess.Should().BeTrue();

        var sheet2 = inspectResult2.Value.Sheets.Should().ContainSingle().Subject;
        var warnings2 = sheet2.SchemaWarnings;
        warnings2.Should().NotBeNull();
        warnings2!
            .Select(w => w.Code)
            .Should()
            .Contain([
                "TEMPLATE_FINGERPRINT_DRIFT",
                "PRESET_STALE_TARGET_FIELDS",
                "PRESET_MISSING_HEADERS",
            ]);

        var allWarnings = warnings1!.Concat(warnings2!).ToList();

        var driftWarning = warnings2!.Single(w => w.Code == "TEMPLATE_FINGERPRINT_DRIFT");
        driftWarning.EntityKey.Should().Be("test.player");
        driftWarning.EntityDisplayNameEn.Should().NotBeNullOrWhiteSpace();
        driftWarning.EntityDisplayNameAr.Should().NotBeNullOrWhiteSpace();

        var staleTargetWarning = warnings2!.Single(w => w.Code == "PRESET_STALE_TARGET_FIELDS");
        staleTargetWarning.PresetName.Should().Be("Stale And Missing Preset");
        staleTargetWarning.Items.Should().Contain("LegacyRemovedField");

        var missingHeadersWarning = warnings2!.Single(w => w.Code == "PRESET_MISSING_HEADERS");
        missingHeadersWarning.PresetName.Should().Be("Stale And Missing Preset");
        missingHeadersWarning.Items.Should().Contain("MissingSourceHeaderCol");

        // Verify strict schema purity: only known structured DTO properties, no prose, and zero raw SHA-256 hex hashes
        var dtoPropNames = typeof(DataExchangeSchemaWarningDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToList();
        dtoPropNames
            .Should()
            .NotContain(n =>
                n.Contains("Message", StringComparison.OrdinalIgnoreCase)
                || n.Contains("Text", StringComparison.OrdinalIgnoreCase)
            );

        var allowedCodes = new HashSet<string>(StringComparer.Ordinal)
        {
            "TEMPLATE_FINGERPRINT_DRIFT",
            "PRESET_INVALID_JSON",
            "PRESET_STALE_TARGET_FIELDS",
            "PRESET_MISSING_HEADERS",
        };

        foreach (var w in allWarnings)
        {
            allowedCodes.Should().Contain(w.Code);
            AssertNoShaHash(w.Code);
            AssertNoShaHash(w.EntityKey);
            AssertNoShaHash(w.EntityDisplayNameEn);
            AssertNoShaHash(w.EntityDisplayNameAr);
            AssertNoShaHash(w.PresetName);
            AssertNoShaHash(w.SheetName);
            if (w.Items is not null)
            {
                foreach (var item in w.Items)
                    AssertNoShaHash(item);
            }
        }
    }

    // =========================================================================
    // SLICE 8: EfCoreEntityDataExchangeProviderBase 500-Row Paging & Preload
    // =========================================================================

    [Fact]
    public async Task EfCoreProviderBase_ExportRowsAsync_Over500Rows_StreamsAcross500RowPagesInCreatedAtDescThenIdAscOrder()
    {
        var tenantId = Guid.NewGuid();
        var queryCount = 0;
        var dbOpts = new DbContextOptionsBuilder<SliceTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .UseMemoryCache(SharedNoOpCache)
            .LogTo(_ => Interlocked.Increment(ref queryCount), [CoreEventId.QueryExecutionPlanned])
            .Options;

        await using var db = new SliceTestDbContext(dbOpts);

        var baseTime = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        var seeded = new List<SliceTestEntity>(1050);
        // Include deliberate CreatedAt ties to exercise secondary OrderBy(Id) ordering
        for (var i = 0; i < 1050; i++)
        {
            seeded.Add(
                new SliceTestEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Name = $"Item-{i:D4}",
                    CreatedAt = baseTime.AddSeconds(i / 3),
                }
            );
        }

        db.Items.AddRange(seeded);
        await db.SaveChangesAsync();

        var expectedOrder = seeded
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Select(x => x.Id.ToString())
            .ToList();

        Volatile.Write(ref queryCount, 0);
        var provider = new SliceTestEfCoreProvider(db);
        var exportedIds = new List<string>(1050);

        await foreach (
            var row in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    tenantId,
                    Search: null,
                    SelectedColumns: ["Id", "Name"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                    MaxRows: 5_000
                )
            )
        )
        {
            exportedIds.Add(row["Id"]!);
        }

        exportedIds.Should().Equal(expectedOrder.ToArray());
        // 1,050 rows at 500/page requires exactly 3 paged queries (500 + 500 + 50)
        Volatile.Read(ref queryCount).Should().Be(3);
    }

    [Fact]
    public async Task EfCoreProviderBase_PreloadExistingEntitiesAsync_Over500Ids_ChunksLookupsInBatchesOf500()
    {
        var tenantId = Guid.NewGuid();
        var queryCount = 0;
        var dbOpts = new DbContextOptionsBuilder<SliceTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .UseMemoryCache(SharedNoOpCache)
            .LogTo(_ => Interlocked.Increment(ref queryCount), [CoreEventId.QueryExecutionPlanned])
            .Options;

        await using var db = new SliceTestDbContext(dbOpts);
        var entities = Enumerable
            .Range(1, 650)
            .Select(i => new SliceTestEntity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = $"Original-{i:D3}",
                CreatedAt = DateTime.UtcNow,
            })
            .ToList();

        db.Items.AddRange(entities);
        await db.SaveChangesAsync();

        var rows = entities
            .Select(
                (e, idx) =>
                    new DataExchangeRowPayload(
                        SheetName: "Items",
                        RowNumber: idx + 2,
                        ExternalKey: null,
                        Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["Id"] = e.Id.ToString(),
                            ["Name"] = $"Updated-{idx + 1:D3}",
                        },
                        ResolvedLookups: new Dictionary<string, Guid>(
                            StringComparer.OrdinalIgnoreCase
                        )
                    )
            )
            .ToList();

        var context = new DataExchangeExecutionContext(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DataExchangeImportMode.Update,
            new HashSet<string>(["Id", "Name"], StringComparer.OrdinalIgnoreCase),
            DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken.None
        );

        var provider = new SliceTestEfCoreProvider(db);

        Volatile.Write(ref queryCount, 0);
        var preloaded = await provider.ExposePreloadAsync(rows, context);
        preloaded.Count.Should().Be(650);
        // 650 IDs chunked by 500 must execute exactly 2 queries (500 + 150)
        Volatile.Read(ref queryCount).Should().Be(2);

        Volatile.Write(ref queryCount, 0);
        var chunkResult = await provider.ExecuteChunkAsync(rows, context);
        chunkResult.Outcomes.Count(o => o.Success && !o.WasCreated).Should().Be(650);
        Volatile.Read(ref queryCount).Should().Be(2);
    }

    // =========================================================================
    // SLICE 9: Post-Review Hardening Regressions (#247, #249, #250)
    // =========================================================================

    [Fact]
    public async Task CustomFieldBridge_ApplyBatchPatchAsync_WhenConfidentialEncryptionThrows_LeavesExistingTrackedValueUntouched()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var currentUser = new MutableHardeningUser(tenantId, ["custom-fields.view-sensitive"]);
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var cfDb = new PostgreSqlCustomFieldsDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var confidentialDef = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            Key = "passport_number",
            LabelEn = "Passport Number",
            LabelAr = "رقم جواز السفر",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
            IsDeleted = false,
        };
        cfDb.CustomFields.Add(confidentialDef);
        var realEncryption = CreateRealFieldEncryptionService();
        const string rawTenantSecret = "hardening-tenant-secret-32-chars!!";
        cfDb.Set<CustomFieldTenantEncryptionKey>()
            .Add(
                new CustomFieldTenantEncryptionKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantCode = "TENANT_HARDENING",
                    Status = EncryptionKeyStatus.Active,
                    ActiveVersion = 1,
                    EncryptedTenantSecret = realEncryption.EncryptTenantSecret(rawTenantSecret),
                }
            );
        await cfDb.SaveChangesAsync();

        var throwOnAttempt = false;
        var localizer = CreateStubLocalizer();
        var registry = new ValueTypeHandlerRegistry([
            new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
        ]);
        var conditionalEncryption = new ConditionalThrowingFieldEncryptionService(
            realEncryption,
            plaintext =>
                throwOnAttempt
                && string.Equals(plaintext, "UNSAFE-NEW-SECRET", StringComparison.Ordinal)
        );

        var bridge = new CustomFieldBatchDataExchangeBridge(
            new CustomFieldRepository(cfDb),
            new CustomFieldValueRepository(cfDb),
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            registry,
            new CustomFieldsUnitOfWork(cfDb),
            currentUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance,
            conditionalEncryption,
            new TenantEncryptionKeyRepository(cfDb)
        );

        var firstErrors = await bridge.ApplyBatchPatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cf:passport_number" },
            [
                new CustomFieldBatchRowInput(
                    2,
                    ownerId,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cf:passport_number"] = "INITIAL-SECRET",
                    }
                ),
            ]
        );
        firstErrors.Should().BeEmpty();

        var trackedRow = await cfDb.CustomFieldValues.SingleAsync(v =>
            v.OwnerEntityId == ownerId && v.CustomFieldId == confidentialDef.Id
        );
        var originalCiphertext = trackedRow.ValueText;
        originalCiphertext.Should().NotBeNullOrWhiteSpace();
        realEncryption.IsEncrypted(originalCiphertext).Should().BeTrue();

        // Keep tracked entity in ChangeTracker while simulated encryption failure happens on scratch copy
        throwOnAttempt = true;
        var secondErrors = await bridge.ApplyBatchPatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cf:passport_number" },
            [
                new CustomFieldBatchRowInput(
                    2,
                    ownerId,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cf:passport_number"] = "UNSAFE-NEW-SECRET",
                    }
                ),
            ]
        );

        secondErrors
            .Should()
            .ContainSingle(e =>
                e.ErrorCode == "CUSTOM_FIELD_PERSISTENCE_FAILED"
                && e.ColumnKey == "cf:passport_number"
            );
        trackedRow.ValueText.Should().Be(originalCiphertext);

        cfDb.ChangeTracker.Clear();
        var persistedAfter = await cfDb
            .CustomFieldValues.AsNoTracking()
            .SingleAsync(v => v.OwnerEntityId == ownerId && v.CustomFieldId == confidentialDef.Id);
        persistedAfter.ValueText.Should().Be(originalCiphertext);
        persistedAfter.ValueText.Should().NotContain("UNSAFE-NEW-SECRET");
        realEncryption
            .Decrypt(
                persistedAfter.ValueText!,
                tenantId,
                "TENANT_HARDENING",
                ownerId,
                confidentialDef.Id,
                customTenantSecret: rawTenantSecret
            )
            .Should()
            .Be("INITIAL-SECRET");
    }

    [Fact]
    public async Task CustomFieldBridge_GetExportValuesBatchAsync_ConfidentialExportProjection_PreservesAllTenValueColumns()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var targetEntityId = Guid.NewGuid();
        var currentUser = new MutableHardeningUser(tenantId, ["custom-fields.view-sensitive"]);
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var cfDb = new PostgreSqlCustomFieldsDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var defs = new Dictionary<string, CustomField>(StringComparer.Ordinal)
        {
            ["cf_text"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_text",
                LabelEn = "Text",
                ValueType = CustomFieldValueType.Text,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_long"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_long",
                LabelEn = "Long",
                ValueType = CustomFieldValueType.LongText,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_select"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_select",
                LabelEn = "Select",
                ValueType = CustomFieldValueType.Select,
                Options = "Alpha\nBeta",
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_bool"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_bool",
                LabelEn = "Bool",
                ValueType = CustomFieldValueType.Boolean,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_number"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_number",
                LabelEn = "Number",
                ValueType = CustomFieldValueType.Number,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_date"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_date",
                LabelEn = "Date",
                ValueType = CustomFieldValueType.Date,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_datetime"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_datetime",
                LabelEn = "DateTime",
                ValueType = CustomFieldValueType.DateTime,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_currency"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_currency",
                LabelEn = "Currency",
                ValueType = CustomFieldValueType.Currency,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
            ["cf_ref"] = new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "cf_ref",
                LabelEn = "Reference",
                ValueType = CustomFieldValueType.EntityReference,
                ReferenceTargetEntityTypeKey = "crm.account",
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
            },
        };
        cfDb.CustomFields.AddRange(defs.Values);

        var realEncryption = CreateRealFieldEncryptionService();
        cfDb.CustomFieldValues.AddRange(
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_text"].Id,
                ValueText = realEncryption.Encrypt(
                    "Alpha Secret",
                    tenantId,
                    "default",
                    ownerId,
                    defs["cf_text"].Id
                ),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_long"].Id,
                ValueLongText = realEncryption.Encrypt(
                    "Long Confidential Narrative",
                    tenantId,
                    "default",
                    ownerId,
                    defs["cf_long"].Id
                ),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_select"].Id,
                ValueText = realEncryption.Encrypt(
                    "Beta",
                    tenantId,
                    "default",
                    ownerId,
                    defs["cf_select"].Id
                ),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_bool"].Id,
                ValueBoolean = true,
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_number"].Id,
                ValueNumber = 42.75m,
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_date"].Id,
                ValueDateOnly = new DateOnly(2026, 11, 15),
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_datetime"].Id,
                ValueDate = new DateTime(2026, 11, 15, 14, 30, 0, DateTimeKind.Utc),
                ValueTimeZoneId = "Africa/Cairo",
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_currency"].Id,
                ValueNumber = 199.50m,
                ValueCurrencyCode = "EGP",
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                CustomFieldId = defs["cf_ref"].Id,
                ValueTargetEntityTypeKey = "crm.account",
                ValueTargetEntityId = targetEntityId,
            }
        );
        await cfDb.SaveChangesAsync();
        cfDb.ChangeTracker.Clear();

        var localizer = CreateStubLocalizer();
        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered("crm.account").Returns(true);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(targetEntityId).Returns("ENC_REF_TARGET");
        var readAuthorizer = Substitute.For<IEntityReadAuthorizer>();

        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
                new LongTextValueTypeHandler(localizer),
                new SelectValueTypeHandler(localizer),
                new BooleanValueTypeHandler(localizer),
                new NumberValueTypeHandler(localizer),
                new DateValueTypeHandler(localizer),
                new DateTimeValueTypeHandler(localizer),
                new CurrencyValueTypeHandler(localizer),
                new EntityReferenceValueTypeHandler(
                    localizer,
                    entityTypeRegistry,
                    idEncryption,
                    readAuthorizer
                ),
            }
        );

        var bridge = new CustomFieldBatchDataExchangeBridge(
            new CustomFieldRepository(cfDb),
            new CustomFieldValueRepository(cfDb),
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            registry,
            new CustomFieldsUnitOfWork(cfDb),
            currentUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance,
            realEncryption,
            new TenantEncryptionKeyRepository(cfDb)
        );

        var exported = await bridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [ownerId],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );

        exported.Should().ContainKey(ownerId);
        var cells = exported[ownerId];
        cells["cf:cf_text"].Should().Be("Alpha Secret");
        cells["cf:cf_long"].Should().Be("Long Confidential Narrative");
        cells["cf:cf_select"].Should().Be("Beta");
        cells["cf:cf_bool"].Should().Be("True");
        cells["cf:cf_number"].Should().Be("42.75");
        cells["cf:cf_date"].Should().Be("2026-11-15");
        cells["cf:cf_datetime"].Should().Contain("Africa/Cairo").And.Contain("2026");
        cells["cf:cf_currency"].Should().Contain("199.50").And.Contain("EGP");
        cells["cf:cf_ref"].Should().Contain("crm.account").And.Contain("ENC_REF_TARGET");
    }

    [Fact]
    public async Task CommitImportChunkAsync_InsertModeExternalKeyConflict_RejectsBeforeExecuteChunkWithAccurateRowTotals()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var provider = new DeterministicPlayerProvider();
        var (orchestrator, db, blobStorage, _) = BuildOrchestrator(
            dbName,
            new HardeningCurrentUser(tenantId),
            [provider]
        );

        db.ExternalLegacyKeyMaps.Add(
            new ExternalLegacyKeyMap
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityKey = "test.player",
                ExternalKey = "EXT-COLLIDE",
                InternalEntityId = Guid.NewGuid(),
                JobId = Guid.NewGuid(),
            }
        );
        await db.SaveChangesAsync();

        var executedExternalKeys = new List<string?>();
        provider.OnBeforeChunk = (_, rows) =>
            executedExternalKeys.AddRange(rows.Select(r => r.ExternalKey));

        // Mixed chunk: colliding key must be filtered BEFORE ExecuteChunkAsync; fresh key commits
        using (
            var mixedXlsx = BuildSingleSheetXlsx(
                "Data",
                ["ExternalKey", "FullName", "Email"],
                [
                    ["EXT-COLLIDE", "Duplicate Player", "dup@club.test"],
                    ["EXT-FRESH", "Fresh Player", "fresh@club.test"],
                ]
            )
        )
        {
            var inspect = await orchestrator.InspectUploadAsync(
                "test.player",
                mixedXlsx,
                "mixed-conflict.xlsx",
                multiSheet: false
            );
            inspect.IsSuccess.Should().BeTrue();

            var exec = await orchestrator.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect.Value.UploadId,
                    "mixed-conflict.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec.IsSuccess.Should().BeTrue();
            exec.Value.TotalRows.Should().Be(2);
            exec.Value.CommittedRows.Should().Be(1);
            exec.Value.RejectedRows.Should().Be(1);
            (exec.Value.CommittedRows + exec.Value.RejectedRows).Should().Be(exec.Value.TotalRows);

            provider.ExecutedChunks.Should().Be(1);
            executedExternalKeys.Should().Equal("EXT-FRESH");

            var rejectedCodes = await ReadRejectedErrorCodesAsync(
                db,
                blobStorage,
                exec.Value.JobId
            );
            rejectedCodes.Should().Equal("EXTERNAL_KEY_CONFLICT");
        }

        // All-conflict chunk: Provider.ExecuteChunkAsync must NOT be invoked at all
        executedExternalKeys.Clear();
        using (
            var allConflictXlsx = BuildSingleSheetXlsx(
                "Data",
                ["ExternalKey", "FullName", "Email"],
                [
                    ["EXT-COLLIDE", "Duplicate Again", "dup2@club.test"],
                ]
            )
        )
        {
            var inspect = await orchestrator.InspectUploadAsync(
                "test.player",
                allConflictXlsx,
                "all-conflict.xlsx",
                multiSheet: false
            );
            inspect.IsSuccess.Should().BeTrue();

            var exec = await orchestrator.ExecuteImportAsync(
                CreateExecuteRequest(
                    inspect.Value.UploadId,
                    "all-conflict.xlsx",
                    DataExchangeImportMode.Insert
                )
            );
            exec.IsSuccess.Should().BeTrue();
            exec.Value.TotalRows.Should().Be(1);
            exec.Value.CommittedRows.Should().Be(0);
            exec.Value.RejectedRows.Should().Be(1);
            (exec.Value.CommittedRows + exec.Value.RejectedRows).Should().Be(exec.Value.TotalRows);

            provider.ExecutedChunks.Should().Be(1); // still 1 (never called for all-conflict chunk)
            executedExternalKeys.Should().BeEmpty();

            var rejectedCodes = await ReadRejectedErrorCodesAsync(
                db,
                blobStorage,
                exec.Value.JobId
            );
            rejectedCodes.Should().Equal("EXTERNAL_KEY_CONFLICT");
        }
    }

    [Fact]
    public async Task GenerateTemplateAsync_And_DownloadArtifactAsync_MultiSheet_FailClosedWithoutFeaturesOrPermissions()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var enabledFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DataTransfer.Access",
            "DataTransfer.Import",
            "DataTransfer.Export",
            "DataTransfer.MultiSheetMigration",
            "Test.PlayerAccess",
            "Test.CoachAccess",
            "Test.Import",
        };
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => enabledFeatures.Contains(ci.ArgAt<string>(1)));
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var user = new MutableHardeningUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "datatransfer.migrations.execute",
                "test.import",
                "test.export",
                "test.create",
                "test.update",
                "test.view",
                "coach.import",
                "coach.export",
                "coach.create",
                "coach.update",
                "coach.view",
            ]
        );

        var playerProvider = new ConfigurableHardeningProvider(
            entityKey: "test.player",
            displayNameEn: "Player",
            requiredFeatureKey: "Test.PlayerAccess",
            permPrefix: "test",
            quotaResourceType: "Players"
        );
        var coachProvider = new ConfigurableHardeningProvider(
            entityKey: "test.coach",
            displayNameEn: "Coach",
            requiredFeatureKey: "Test.CoachAccess",
            permPrefix: "coach",
            quotaResourceType: "Coaches",
            rejectExternalKey: "BAD-COACH"
        );

        var (orchestrator, _, _, _) = BuildOrchestrator(
            dbName,
            user,
            [playerProvider, coachProvider],
            featureChecker: featureChecker
        );

        // 1. Seed real multi-sheet job containing a rejected row so RejectedBlobKey & PlanJson are written
        Guid multiSheetJobId;
        using (var wb = new XLWorkbook())
        {
            var pSheet = wb.Worksheets.Add("Players");
            pSheet.Cell(1, 1).Value = "ExternalKey";
            pSheet.Cell(1, 2).Value = "FullName";
            pSheet.Cell(1, 3).Value = "Email";
            pSheet.Cell(2, 1).Value = "P-1";
            pSheet.Cell(2, 2).Value = "Player One";
            pSheet.Cell(2, 3).Value = "p1@club.test";

            var cSheet = wb.Worksheets.Add("Coaches");
            cSheet.Cell(1, 1).Value = "ExternalKey";
            cSheet.Cell(1, 2).Value = "FullName";
            cSheet.Cell(1, 3).Value = "Email";
            cSheet.Cell(2, 1).Value = "BAD-COACH";
            cSheet.Cell(2, 2).Value = "Coach Bad";
            cSheet.Cell(2, 3).Value = "bad@club.test";

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;

            var inspect = await orchestrator.InspectUploadAsync(
                "test.player",
                ms,
                "multi-gate.xlsx",
                multiSheet: true
            );
            inspect.IsSuccess.Should().BeTrue();

            var exec = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "multi-gate.xlsx",
                    EntityKey: "test.player",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings:
                    [
                        new DataExchangeSheetMappingInputDto(
                            "Players",
                            "test.player",
                            DataExchangeImportMode.Insert,
                            [
                                new("ExternalKey", "ExternalKey"),
                                new("FullName", "FullName"),
                                new("Email", "Email"),
                            ]
                        ),
                        new DataExchangeSheetMappingInputDto(
                            "Coaches",
                            "test.coach",
                            DataExchangeImportMode.Insert,
                            [
                                new("ExternalKey", "ExternalKey"),
                                new("FullName", "FullName"),
                                new("Email", "Email"),
                            ]
                        ),
                    ]
                )
            );
            exec.IsSuccess.Should().BeTrue();
            exec.Value.HasRejectedWorkbook.Should().BeTrue();
            multiSheetJobId = exec.Value.JobId;
        }

        // 2. GenerateTemplateAsync(multiSheet: true) fail-closed gates
        enabledFeatures.Remove("DataTransfer.MultiSheetMigration");
        (
            await orchestrator.GenerateTemplateAsync(
                "test.player",
                "xlsx",
                "en",
                multiSheet: true,
                ["test.player", "test.coach"]
            )
        )
            .Error.Code.Should()
            .Be("FeatureDisabled");
        enabledFeatures.Add("DataTransfer.MultiSheetMigration");

        user.RemovePermission("datatransfer.migrations.execute");
        (
            await orchestrator.GenerateTemplateAsync(
                "test.player",
                "xlsx",
                "en",
                multiSheet: true,
                ["test.player", "test.coach"]
            )
        )
            .Error.Code.Should()
            .Be("DataTransfer.Forbidden");
        user.AddPermission("datatransfer.migrations.execute");

        enabledFeatures.Remove("Test.CoachAccess");
        (
            await orchestrator.GenerateTemplateAsync(
                "test.player",
                "xlsx",
                "en",
                multiSheet: true,
                ["test.player", "test.coach"]
            )
        )
            .Error.Code.Should()
            .Be("FeatureDisabled");
        enabledFeatures.Add("Test.CoachAccess");

        (
            await orchestrator.GenerateTemplateAsync(
                "test.player",
                "xlsx",
                "en",
                multiSheet: true,
                ["test.player", "test.coach"]
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // 3. DownloadArtifactAsync fail-closed gates across artifact kind, multi-sheet, and secondary entity PBAC/feature
        (await orchestrator.DownloadArtifactAsync(multiSheetJobId, "raw-source"))
            .Error.Code.Should()
            .Be("DataTransfer.InvalidArtifactKind");

        enabledFeatures.Remove("DataTransfer.MultiSheetMigration");
        (await orchestrator.DownloadArtifactAsync(multiSheetJobId, "rejected"))
            .Error.Code.Should()
            .Be("DataTransfer.FeatureDisabled");
        enabledFeatures.Add("DataTransfer.MultiSheetMigration");

        user.RemovePermission("datatransfer.migrations.execute");
        (await orchestrator.DownloadArtifactAsync(multiSheetJobId, "rejected"))
            .Error.Code.Should()
            .Be("DataTransfer.Forbidden");
        user.AddPermission("datatransfer.migrations.execute");

        enabledFeatures.Remove("Test.CoachAccess");
        (await orchestrator.DownloadArtifactAsync(multiSheetJobId, "rejected"))
            .Error.Code.Should()
            .Be("DataTransfer.FeatureDisabled");
        enabledFeatures.Add("Test.CoachAccess");

        user.RemovePermission("coach.view");
        (await orchestrator.DownloadArtifactAsync(multiSheetJobId, "rejected"))
            .Error.Code.Should()
            .Be("DataTransfer.Forbidden");
        user.AddPermission("coach.view");

        var validDownload = await orchestrator.DownloadArtifactAsync(multiSheetJobId, "rejected");
        validDownload.IsSuccess.Should().BeTrue();
        await validDownload.Value.Content.DisposeAsync();
    }

    [Fact]
    public async Task CancelJobAsync_MultiSheetQueuedJob_ReleasesAllDistinctQuotaLeases()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var leasePlayers = Guid.NewGuid();
        var leaseCoaches = Guid.NewGuid();

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(1000);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 1000, 1000));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                "Players",
                Arg.Any<int>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => new QuotaReservationLeaseResult(
                true,
                leasePlayers,
                ci.ArgAt<int>(2),
                800,
                1000,
                null
            ));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                "Coaches",
                Arg.Any<int>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => new QuotaReservationLeaseResult(
                true,
                leaseCoaches,
                ci.ArgAt<int>(2),
                700,
                1000,
                null
            ));

        var user = new MutableHardeningUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "datatransfer.migrations.execute",
                "test.import",
                "test.export",
                "test.create",
                "test.update",
                "test.view",
                "coach.import",
                "coach.export",
                "coach.create",
                "coach.update",
                "coach.view",
            ]
        );

        var playerProvider = new ConfigurableHardeningProvider(
            entityKey: "test.player",
            displayNameEn: "Player",
            requiredFeatureKey: "DataTransfer.Enabled",
            permPrefix: "test",
            quotaResourceType: "Players",
            quotaFeatureKey: "Test.MaxPlayers"
        );
        var coachProvider = new ConfigurableHardeningProvider(
            entityKey: "test.coach",
            displayNameEn: "Coach",
            requiredFeatureKey: "DataTransfer.Enabled",
            permPrefix: "coach",
            quotaResourceType: "Coaches",
            quotaFeatureKey: "Test.MaxCoaches"
        );

        var (orchestrator, _, _, _) = BuildOrchestrator(
            dbName,
            user,
            [playerProvider, coachProvider],
            quotaCounter: quotaCounter,
            featureChecker: featureChecker
        );

        Guid jobId;
        using (var wb = new XLWorkbook())
        {
            var pSheet = wb.Worksheets.Add("Players");
            pSheet.Cell(1, 1).Value = "ExternalKey";
            pSheet.Cell(1, 2).Value = "FullName";
            pSheet.Cell(1, 3).Value = "Email";
            for (var i = 1; i <= 200; i++)
            {
                pSheet.Cell(i + 1, 1).Value = $"PL-{i:D3}";
                pSheet.Cell(i + 1, 2).Value = $"Player {i}";
                pSheet.Cell(i + 1, 3).Value = $"pl{i}@club.test";
            }

            var cSheet = wb.Worksheets.Add("Coaches");
            cSheet.Cell(1, 1).Value = "ExternalKey";
            cSheet.Cell(1, 2).Value = "FullName";
            cSheet.Cell(1, 3).Value = "Email";
            for (var i = 1; i <= 51; i++)
            {
                cSheet.Cell(i + 1, 1).Value = $"CO-{i:D3}";
                cSheet.Cell(i + 1, 2).Value = $"Coach {i}";
                cSheet.Cell(i + 1, 3).Value = $"co{i}@club.test";
            }

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;

            var inspect = await orchestrator.InspectUploadAsync(
                "test.player",
                ms,
                "multi-cancel.xlsx",
                multiSheet: true
            );
            inspect.IsSuccess.Should().BeTrue();

            var enqueue = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "multi-cancel.xlsx",
                    EntityKey: "test.player",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings:
                    [
                        new DataExchangeSheetMappingInputDto(
                            "Players",
                            "test.player",
                            DataExchangeImportMode.Insert,
                            [
                                new("ExternalKey", "ExternalKey"),
                                new("FullName", "FullName"),
                                new("Email", "Email"),
                            ]
                        ),
                        new DataExchangeSheetMappingInputDto(
                            "Coaches",
                            "test.coach",
                            DataExchangeImportMode.Insert,
                            [
                                new("ExternalKey", "ExternalKey"),
                                new("FullName", "FullName"),
                                new("Email", "Email"),
                            ]
                        ),
                    ]
                )
            );
            enqueue.IsSuccess.Should().BeTrue();
            enqueue.Value.ExecutedSynchronously.Should().BeFalse();
            enqueue.Value.Status.Should().Be(DataTransferJobStatus.Queued);
            jobId = enqueue.Value.JobId;
        }

        var cancel = await orchestrator.CancelJobAsync(jobId);
        cancel.IsSuccess.Should().BeTrue();
        cancel.Value.Status.Should().Be(DataTransferJobStatus.Cancelled);

        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leasePlayers, 0, Arg.Any<CancellationToken>());
        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseCoaches, 0, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecoverOrphanedRunningJobsAsync_AbortsRecoveryWhenReloadedRowIsFreshOrActiveInCancellationRegistry()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        await using var registrySp = new ServiceCollection().BuildServiceProvider();
        using var cancelRegistry = new DataTransferImmediateWorker(
            registrySp,
            NullLogger<DataTransferImmediateWorker>.Instance
        );
        var quotaCounter = Substitute.For<IQuotaCounterService>();

        var freshHeartbeatJobId = Guid.NewGuid();
        var becameActiveJobId = Guid.NewGuid();
        var alreadyActiveJobId = Guid.NewGuid();
        var leaseFresh = Guid.NewGuid();
        var leaseBecameActive = Guid.NewGuid();
        var leaseAlreadyActive = Guid.NewGuid();

        var seededFreshFired = 0;
        var seededActiveFired = 0;
        var interceptor = new CompetingOrphanRaceInterceptor(job =>
        {
            if (job.Id == freshHeartbeatJobId && Interlocked.Exchange(ref seededFreshFired, 1) == 0)
            {
                using var sideDb = CreateDataTransferDb(dbName, new HardeningCurrentUser(tenantId));
                var live = sideDb
                    .Jobs.IgnoreQueryFilters()
                    .Single(j => j.Id == freshHeartbeatJobId);
                live.ModifiedAt = DateTime.UtcNow; // Heartbeat refreshed -> no longer stale
                live.RowVersion = Guid.NewGuid().ToByteArray();
                sideDb.SaveChanges();
            }
            else if (
                job.Id == becameActiveJobId
                && Interlocked.Exchange(ref seededActiveFired, 1) == 0
            )
            {
                cancelRegistry.RegisterJob(becameActiveJobId, CancellationToken.None);
                using var sideDb = CreateDataTransferDb(dbName, new HardeningCurrentUser(tenantId));
                var live = sideDb.Jobs.IgnoreQueryFilters().Single(j => j.Id == becameActiveJobId);
                live.RowVersion = Guid.NewGuid().ToByteArray();
                sideDb.SaveChanges();
            }
        });

        var (workerOrch, db, _, _) = BuildOrchestrator(
            dbName,
            new HardeningUnauthenticatedUser(),
            [new DeterministicPlayerProvider()],
            quotaCounter: quotaCounter,
            cancellationRegistry: cancelRegistry,
            interceptors: interceptor
        );

        db.Jobs.AddRange(
            new DataTransferJob
            {
                Id = freshHeartbeatJobId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-30),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-20),
                QuotaResourceType = "Players",
                QuotaLeaseId = leaseFresh,
                ReservedQuotaSlots = 10,
                CreatedRows = 2,
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = becameActiveJobId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-30),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-20),
                QuotaResourceType = "Players",
                QuotaLeaseId = leaseBecameActive,
                ReservedQuotaSlots = 12,
                CreatedRows = 3,
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = alreadyActiveJobId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Running,
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-30),
                ModifiedAt = DateTime.UtcNow.AddMinutes(-20),
                QuotaResourceType = "Players",
                QuotaLeaseId = leaseAlreadyActive,
                ReservedQuotaSlots = 8,
                CreatedRows = 1,
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await db.SaveChangesAsync();

        cancelRegistry.RegisterJob(alreadyActiveJobId, CancellationToken.None);

        var processed = await workerOrch.ProcessPendingJobsAsync();
        processed.Should().Be(0);

        Volatile.Read(ref seededFreshFired).Should().Be(1);
        Volatile.Read(ref seededActiveFired).Should().Be(1);

        db.ChangeTracker.Clear();
        var freshAfter = await db
            .Jobs.IgnoreQueryFilters()
            .SingleAsync(j => j.Id == freshHeartbeatJobId);
        var becameActiveAfter = await db
            .Jobs.IgnoreQueryFilters()
            .SingleAsync(j => j.Id == becameActiveJobId);
        var alreadyActiveAfter = await db
            .Jobs.IgnoreQueryFilters()
            .SingleAsync(j => j.Id == alreadyActiveJobId);

        freshAfter.Status.Should().Be(DataTransferJobStatus.Running);
        freshAfter.CompletedAtUtc.Should().BeNull();
        becameActiveAfter.Status.Should().Be(DataTransferJobStatus.Running);
        becameActiveAfter.CompletedAtUtc.Should().BeNull();
        alreadyActiveAfter.Status.Should().Be(DataTransferJobStatus.Running);
        alreadyActiveAfter.CompletedAtUtc.Should().BeNull();

        await quotaCounter
            .DidNotReceive()
            .ReconcileReservationLeaseAsync(
                leaseFresh,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .DidNotReceive()
            .ReconcileReservationLeaseAsync(
                leaseBecameActive,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .DidNotReceive()
            .ReconcileReservationLeaseAsync(
                leaseAlreadyActive,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );

        cancelRegistry.UnregisterJob(becameActiveJobId);
        cancelRegistry.UnregisterJob(alreadyActiveJobId);
    }

    [Fact]
    public async Task QuotaCounterService_And_EnsureImportGateAsync_FailClosedOnFiniteQuotaProvisioningError()
    {
        var tenantId = Guid.NewGuid();

        // 1. QuotaCounterService directly: finite maxLimit >= 0 rethrows, unlimited -1 does not
        var failingRepo = Substitute.For<IQuotaCounterRepository>();
        failingRepo
            .EnsureCounterAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromException(
                    new InvalidOperationException("Simulated counter persistence outage")
                )
            );

        var services = new ServiceCollection();
        services.AddScoped<IQuotaCounterRepository>(_ => failingRepo);
        await using var sp = services.BuildServiceProvider();
        var quotaService = new QuotaCounterService(sp, NullLogger<QuotaCounterService>.Instance);

        await quotaService
            .Invoking(s => s.EnsureCounterAsync(tenantId, "Players", 25, 0))
            .Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Simulated counter*");

        await quotaService
            .Invoking(s => s.EnsureCounterAsync(tenantId, "Players", -1, 0))
            .Should()
            .NotThrowAsync();

        // 2. DataExchangeOrchestrator EnsureImportGateAsync: InspectUploadAsync & ExecuteImportAsync fail closed
        var limit = 25;
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, "Test.MaxPlayers", Arg.Any<CancellationToken>())
            .Returns(_ => limit);

        var quotaMock = Substitute.For<IQuotaCounterService>();
        quotaMock
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 25, 25));
        quotaMock
            .EnsureCounterAsync(
                tenantId,
                "Players",
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<int>(2) >= 0
                    ? Task.FromException(
                        new InvalidOperationException("Provisioning DB unavailable")
                    )
                    : Task.CompletedTask
            );

        var provider = new ConfigurableHardeningProvider(
            entityKey: "test.player",
            displayNameEn: "Player",
            requiredFeatureKey: "DataTransfer.Enabled",
            permPrefix: "test",
            quotaResourceType: "Players",
            quotaFeatureKey: "Test.MaxPlayers"
        );
        var (orchestrator, _, _, _) = BuildOrchestrator(
            Guid.NewGuid().ToString("N"),
            new HardeningCurrentUser(tenantId),
            [provider],
            quotaCounter: quotaMock,
            featureChecker: featureChecker
        );

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["P-01", "Player One", "p1@club.test"],
            ]
        );

        var blockedInspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "gate-fail.xlsx",
            multiSheet: false
        );
        blockedInspect.IsFailure.Should().BeTrue();
        blockedInspect.Error.Code.Should().Be("DATA_TRANSFER_QUOTA_PROVISIONING_FAILED");

        // Switch limit to unlimited (-1) to obtain a valid UploadId, then switch back to finite (25) before ExecuteImportAsync
        limit = -1;
        xlsx.Position = 0;
        var unlimitedInspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "gate-ok.xlsx",
            multiSheet: false
        );
        unlimitedInspect.IsSuccess.Should().BeTrue();

        limit = 25;
        var blockedExec = await orchestrator.ExecuteImportAsync(
            CreateExecuteRequest(
                unlimitedInspect.Value.UploadId,
                "gate-ok.xlsx",
                DataExchangeImportMode.Insert
            )
        );
        blockedExec.IsFailure.Should().BeTrue();
        blockedExec.Error.Code.Should().Be("DATA_TRANSFER_QUOTA_PROVISIONING_FAILED");
    }

    // =========================================================================
    // Test Helpers & Harness
    // =========================================================================

    private static void AssertNoShaHash(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        SixtyFourHexRegex
            .IsMatch(value)
            .Should()
            .BeFalse($"warning DTO should not expose raw SHA hash '{value}'");
    }

    private static DataExchangeEntityDescriptor CreateMinimalDescriptor(
        string entityKey,
        IReadOnlyList<string> parentEntityKeys
    ) =>
        new(
            EntityKey: entityKey,
            OwningModule: "Test",
            DisplayNameEn: entityKey,
            DisplayNameAr: entityKey,
            DescriptionEn: entityKey,
            DescriptionAr: entityKey,
            RequiredFeatureKey: "DataTransfer.Enabled",
            ModuleImportFeatureKey: "Test.Import",
            RequiredImportPermission: "test.import",
            RequiredExportPermission: "test.export",
            RequiredCreatePermission: "test.create",
            RequiredUpdatePermission: "test.update",
            RequiredViewPermission: "test.view",
            QuotaResourceType: null,
            SupportsBulkAutoCreateLookup: false,
            SupportsIdentityOnboardingModes: false,
            SupportedModes: [DataExchangeImportMode.Insert, DataExchangeImportMode.Upsert],
            ParentEntityKeys: parentEntityKeys,
            Columns:
            [
                new(
                    "ExternalKey",
                    "External Key",
                    "المفتاح المرجعي",
                    DataExchangeColumnType.String
                ),
                new("Name", "Name", "الاسم", DataExchangeColumnType.String, IsRequired: true),
            ]
        );

    private static DataExchangeExecuteImportRequestDto CreateExecuteRequest(
        Guid uploadId,
        string fileName,
        DataExchangeImportMode mode
    ) =>
        new(
            uploadId,
            "xlsx",
            fileName,
            "test.player",
            IsMultiSheet: false,
            mode,
            DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            Mappings:
            [
                new("ExternalKey", "ExternalKey"),
                new("FullName", "FullName"),
                new("Email", "Email"),
            ],
            SheetMappings: null
        );

    private static async Task<List<string>> ReadRejectedErrorCodesAsync(
        PostgreSqlDataTransferDbContext db,
        HardeningBlobStorage blobStorage,
        Guid jobId
    )
    {
        db.ChangeTracker.Clear();
        var job = await db.Jobs.IgnoreQueryFilters().FirstAsync(j => j.Id == jobId);
        job.RejectedBlobKey.Should().NotBeNullOrWhiteSpace();
        using var stream = await blobStorage.DownloadAsync("data-transfer", job.RejectedBlobKey!);
        stream.Should().NotBeNull();

        using var wb = new XLWorkbook(stream!);
        var ws = wb.Worksheets.First();
        var errorCodeCol = Enumerable
            .Range(1, ws.LastColumnUsed()!.ColumnNumber())
            .First(c =>
                string.Equals(
                    ws.Cell(1, c).GetString(),
                    "_ErrorCode",
                    StringComparison.OrdinalIgnoreCase
                )
            );

        var codes = new List<string>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= lastRow; r++)
            codes.Add(ws.Cell(r, errorCodeCol).GetString());
        return codes;
    }

    private static MemoryStream BuildSingleSheetXlsx(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows
    )
    {
        var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add(sheetName);
            for (var c = 0; c < headers.Count; c++)
                ws.Cell(1, c + 1).Value = headers[c];

            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < rows[r].Count; c++)
                    ws.Cell(r + 2, c + 1).Value = rows[r][c];
            }

            wb.SaveAs(ms);
        }
        ms.Position = 0;
        return ms;
    }

    private static PostgreSqlDataTransferDbContext CreateDataTransferDb(
        string dbName,
        ICurrentUser currentUser,
        params IInterceptor[] interceptors
    )
    {
        var builder =
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>().UseInMemoryDatabase(
                dbName
            );
        if (interceptors.Length > 0)
            builder.AddInterceptors(interceptors);

        return new PostgreSqlDataTransferDbContext(
            builder.Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        HardeningBlobStorage BlobStorage,
        IQuotaCounterService QuotaCounter
    ) BuildOrchestrator(
        string dbName,
        ICurrentUser currentUser,
        IEnumerable<IEntityDataExchangeProvider> providers,
        HardeningBlobStorage? sharedBlobs = null,
        IQuotaCounterService? quotaCounter = null,
        IDataTransferCancellationRegistry? cancellationRegistry = null,
        IFeatureChecker? featureChecker = null,
        params IInterceptor[] interceptors
    )
    {
        var db = CreateDataTransferDb(dbName, currentUser, interceptors);
        var blobs = sharedBlobs ?? new HardeningBlobStorage();

        var effectiveFeatureChecker = featureChecker;
        if (effectiveFeatureChecker is null)
        {
            effectiveFeatureChecker = Substitute.For<IFeatureChecker>();
            effectiveFeatureChecker
                .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(true);
            effectiveFeatureChecker
                .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(-1);
        }

        var quota = quotaCounter;
        if (quota is null)
        {
            quota = Substitute.For<IQuotaCounterService>();
            quota
                .GetQuotaStatusAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
            quota
                .TryReserveSlotsAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<int>(),
                    Arg.Any<TimeSpan>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(ci => new QuotaReservationLeaseResult(
                    true,
                    Guid.NewGuid(),
                    ci.ArgAt<int>(2),
                    1000,
                    -1,
                    null
                ));
        }

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var userInfoResolver = Substitute.For<IUserInfoResolver>();
        userInfoResolver
            .IsActiveUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var userPermissionCache = Substitute.For<IUserPermissionCache>();
        userPermissionCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    currentUser.Permissions.Concat([
                        "datatransfer.jobs.manage",
                        "datatransfer.jobs.view",
                        "test.import",
                        "test.export",
                        "test.create",
                        "test.update",
                        "test.view",
                        "crm.leads.import",
                        "crm.leads.create",
                        "crm.leads.update",
                        "crm.leads.view",
                        "crm.leads.export",
                    ]),
                    StringComparer.OrdinalIgnoreCase
                )
            );
        userPermissionCache
            .GetIsSystemProtectedUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(currentUser.IsSystemProtectedUser);

        var tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        tenantInfoResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new TenantBasicInfo(
                ci.ArgAt<Guid>(0),
                "Test Tenant",
                "TEST",
                IsActive: true,
                IsSuspended: false
            ));

        var accountRevocationCache = Substitute.For<IAccountRevocationCache>();
        accountRevocationCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        accountRevocationCache
            .IsJtiRevokedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobs,
            currentUser,
            effectiveFeatureChecker,
            quota,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            cancellationRegistry: cancellationRegistry,
            userInfoResolver: userInfoResolver,
            userPermissionCache: userPermissionCache,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache
        );

        return (orchestrator, db, blobs, quota);
    }

    private sealed class DeterministicPlayerProvider(Func<string?, Guid>? idFactory = null)
        : IEntityDataExchangeProvider
    {
        private Func<string?, Guid> _idFactory = idFactory ?? (_ => Guid.NewGuid());
        private int _chunkIndex;

        public int ExecutedChunks => Volatile.Read(ref _chunkIndex);
        public Action<int, IReadOnlyList<DataExchangeRowPayload>>? OnBeforeChunk { get; set; }

        public void SetIdFactory(Func<string?, Guid> idFactory) => _idFactory = idFactory;

        public string EntityKey => "test.player";

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey,
                    "Test",
                    "Player",
                    "لاعب",
                    "Player import test descriptor",
                    "وصف اختبار اللاعب",
                    "DataTransfer.Enabled",
                    "Test.Import",
                    "test.import",
                    "test.export",
                    "test.create",
                    "test.update",
                    "test.view",
                    "Players",
                    false,
                    true,
                    [
                        DataExchangeImportMode.Insert,
                        DataExchangeImportMode.Update,
                        DataExchangeImportMode.Upsert,
                    ],
                    [],
                    [
                        new(
                            "ExternalKey",
                            "External Key",
                            "المفتاح المرجعي",
                            DataExchangeColumnType.String
                        ),
                        new(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                        new(
                            "Email",
                            "Email",
                            "البريد",
                            DataExchangeColumnType.Email,
                            IsRequired: true,
                            IsNaturalKey: true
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
        )
        {
            var currentChunk = Interlocked.Increment(ref _chunkIndex);
            OnBeforeChunk?.Invoke(currentChunk, rows);

            var outcomes = rows.Select(r => new DataExchangeRowOutcome(
                    r.RowNumber,
                    true,
                    _idFactory(r.ExternalKey),
                    true,
                    r.ExternalKey,
                    null,
                    null,
                    null
                ))
                .ToList();

            return ValueTask.FromResult(new DataExchangeChunkResult(outcomes, outcomes.Count));
        }

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    public sealed class SliceTestEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        private Guid? _tenantId;

        public Guid? TenantId
        {
            get => _tenantId;
            init => _tenantId = value;
        }

        Guid? ITenantAwareEntity.TenantId
        {
            get => TenantId;
            set
            {
                if (!_tenantId.HasValue)
                    _tenantId = value;
            }
        }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class SliceTestDbContext(DbContextOptions<SliceTestDbContext> options)
        : DbContext(options)
    {
        public DbSet<SliceTestEntity> Items => Set<SliceTestEntity>();
    }

    private sealed class SliceTestEfCoreProvider(SliceTestDbContext db)
        : EfCoreEntityDataExchangeProviderBase<SliceTestEntity, SliceTestDbContext>(db)
    {
        public override string EntityKey => "test.slice-item";

        public ValueTask<IReadOnlyDictionary<int, SliceTestEntity>> ExposePreloadAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => PreloadExistingEntitiesAsync(rows, context);

        protected override DataExchangeEntityDescriptor BuildDescriptor(Guid tenantId) =>
            new(
                EntityKey,
                "Test",
                "Slice Item",
                "عنصر",
                "Slice 8 test entity",
                "كيان اختبار",
                "DataTransfer.Enabled",
                "Test.Import",
                "test.import",
                "test.export",
                "test.create",
                "test.update",
                "test.view",
                null,
                false,
                false,
                [
                    DataExchangeImportMode.Insert,
                    DataExchangeImportMode.Update,
                    DataExchangeImportMode.Upsert,
                ],
                [],
                [
                    new("Id", "Id", "المعرف", DataExchangeColumnType.String),
                    new("Name", "Name", "الاسم", DataExchangeColumnType.String, IsRequired: true),
                ]
            );

        protected override ValueTask<SliceTestEntity> CreateEntityAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) =>
            ValueTask.FromResult(
                new SliceTestEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = context.TenantId,
                    Name = GetValue(row.Values, "Name") ?? string.Empty,
                    CreatedAt = DateTime.UtcNow,
                }
            );

        protected override ValueTask UpdateEntityAsync(
            SliceTestEntity existing,
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        )
        {
            existing.Name = GetValue(row.Values, "Name") ?? existing.Name;
            return ValueTask.CompletedTask;
        }

        protected override string? ExtractExportColumnValue(
            SliceTestEntity entity,
            string columnKey
        ) =>
            columnKey switch
            {
                "Name" => entity.Name,
                _ => null,
            };
    }

    private sealed class HardeningCurrentUser(Guid tenantId) : ICurrentUser
    {
        private static readonly HashSet<string> Perms = new(StringComparer.OrdinalIgnoreCase)
        {
            "test.import",
            "test.export",
            "test.create",
            "test.update",
            "test.view",
            "datatransfer.jobs.view",
            "datatransfer.jobs.manage",
            "datatransfer.migrations.execute",
            "datatransfer.presets.manage",
        };

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "hardening-tester";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => Perms;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "EnterpriseHardeningTests";

        public bool HasPermission(string permission) => Perms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            Perms.Contains(permission) && targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class HardeningUnauthenticatedUser : ICurrentUser
    {
        public Guid? Id => null;
        public string? Username => null;
        public bool IsAuthenticated => false;
        public bool IsOperationalUser => false;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => null;
        public Guid? ClaimTenantId => null;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => null;
        public IEnumerable<string> Roles => [];
        public IEnumerable<string> Permissions => [];
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => null;
        public string? UserAgent => null;

        public bool HasPermission(string permission) => false;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) => false;

        public bool CanAccessTenant(Guid? targetTenantId) => false;

        public bool HasRole(string role) => false;

        public string? GetClaim(string claimType) => null;
    }

    private sealed class HardeningBlobStorage : IBlobStorage
    {
        private readonly Dictionary<(string Container, string FileName), byte[]> _store = new();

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
            _store[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        )
        {
            if (_store.TryGetValue((container, fileName), out var bytes))
                return Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false));
            return Task.FromResult<Stream?>(null);
        }

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.Remove((container, fileName)));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"memory://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.ContainsKey((container, fileName)));
    }

    private sealed class NonCachingMemoryCache : IMemoryCache
    {
        public bool TryGetValue(object key, out object? value)
        {
            value = null;
            return false;
        }

        public ICacheEntry CreateEntry(object key) => new NoOpCacheEntry(key);

        public void Remove(object key) { }

        public void Dispose() { }

        private sealed class NoOpCacheEntry(object key) : ICacheEntry
        {
            public object Key { get; } = key;
            public object? Value { get; set; }
            public DateTimeOffset? AbsoluteExpiration { get; set; }
            public TimeSpan? AbsoluteExpirationRelativeToNow { get; set; }
            public TimeSpan? SlidingExpiration { get; set; }
            public IList<IChangeToken> ExpirationTokens { get; } = [];
            public IList<PostEvictionCallbackRegistration> PostEvictionCallbacks { get; } = [];
            public CacheItemPriority Priority { get; set; }
            public long? Size { get; set; }

            public void Dispose() { }
        }
    }

    private static ILocalizer CreateStubLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        localizer.CurrentLanguage.Returns("en");
        return localizer;
    }

    private static IFieldEncryptionService CreateRealFieldEncryptionService()
    {
        var config = new ConfigurationBuilder().Build();
        var keyManagement = new LocalKeyManagementProvider(
            config,
            NullLogger<LocalKeyManagementProvider>.Instance
        );
        return new FieldEncryptionService(
            keyManagement,
            NullLogger<FieldEncryptionService>.Instance
        );
    }

    private sealed class ConditionalThrowingFieldEncryptionService(
        IFieldEncryptionService inner,
        Func<string, bool> shouldThrowOnEncrypt
    ) : IFieldEncryptionService
    {
        public bool IsEncrypted(string? value) => inner.IsEncrypted(value);

        public EncryptionPayloadFormat DetectFormat(string? value) => inner.DetectFormat(value);

        public string Encrypt(
            string plainText,
            Guid tenantId,
            string tenantCode,
            Guid entityId,
            Guid fieldDefinitionId,
            int? tenantVersion = null,
            string? customTenantSecret = null,
            int? platformKeyId = null
        )
        {
            if (shouldThrowOnEncrypt(plainText))
                throw new InvalidOperationException("Simulated encryption failure");

            return inner.Encrypt(
                plainText,
                tenantId,
                tenantCode,
                entityId,
                fieldDefinitionId,
                tenantVersion,
                customTenantSecret,
                platformKeyId
            );
        }

        public string Decrypt(
            string cipherText,
            Guid tenantId,
            string tenantCode,
            Guid entityId,
            Guid fieldDefinitionId,
            string? customTenantSecret = null
        ) =>
            inner.Decrypt(
                cipherText,
                tenantId,
                tenantCode,
                entityId,
                fieldDefinitionId,
                customTenantSecret
            );

        public bool CanDecrypt(
            string cipherText,
            Guid tenantId,
            string tenantCode,
            Guid entityId,
            Guid fieldDefinitionId,
            string? customTenantSecret = null
        ) =>
            inner.CanDecrypt(
                cipherText,
                tenantId,
                tenantCode,
                entityId,
                fieldDefinitionId,
                customTenantSecret
            );

        public int ParsePlatformKeyId(string cipherText) => inner.ParsePlatformKeyId(cipherText);

        public int ParseTenantKeyVersion(string cipherText) =>
            inner.ParseTenantKeyVersion(cipherText);

        public string EncryptTenantSecret(string rawSecret, int platformKeyId = 0) =>
            inner.EncryptTenantSecret(rawSecret, platformKeyId);

        public string DecryptTenantSecret(string encryptedSecret, int platformKeyId = 0) =>
            inner.DecryptTenantSecret(encryptedSecret, platformKeyId);

        public string Encrypt(string plainText)
        {
            if (shouldThrowOnEncrypt(plainText))
                throw new InvalidOperationException("Simulated encryption failure");

            return inner.Encrypt(plainText);
        }

        public string Decrypt(string cipherText) => inner.Decrypt(cipherText);
    }

    private sealed class MutableHardeningUser(Guid tenantId, IEnumerable<string> initialPermissions)
        : ICurrentUser
    {
        private readonly HashSet<string> _permissions = new(
            initialPermissions,
            StringComparer.OrdinalIgnoreCase
        );

        public void AddPermission(string permission) => _permissions.Add(permission);

        public void RemovePermission(string permission) => _permissions.Remove(permission);

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "hardening-mutable";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => _permissions;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "EnterpriseHardeningTests";

        public bool HasPermission(string permission) => _permissions.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            _permissions.Contains(permission) && targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class ConfigurableHardeningProvider(
        string entityKey,
        string displayNameEn,
        string requiredFeatureKey,
        string permPrefix,
        string? quotaResourceType = null,
        string? quotaFeatureKey = null,
        string? rejectExternalKey = null
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => entityKey;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey,
                    "Test",
                    displayNameEn,
                    displayNameEn,
                    $"{displayNameEn} test descriptor",
                    displayNameEn,
                    requiredFeatureKey,
                    "Test.Import",
                    $"{permPrefix}.import",
                    $"{permPrefix}.export",
                    $"{permPrefix}.create",
                    $"{permPrefix}.update",
                    $"{permPrefix}.view",
                    quotaResourceType,
                    false,
                    false,
                    [
                        DataExchangeImportMode.Insert,
                        DataExchangeImportMode.Update,
                        DataExchangeImportMode.Upsert,
                    ],
                    [],
                    [
                        new(
                            "ExternalKey",
                            "External Key",
                            "المفتاح المرجعي",
                            DataExchangeColumnType.String
                        ),
                        new(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                        new(
                            "Email",
                            "Email",
                            "البريد",
                            DataExchangeColumnType.Email,
                            IsRequired: true,
                            IsNaturalKey: true
                        ),
                    ],
                    QuotaFeatureKey: quotaFeatureKey
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        )
        {
            var outcomes = rows.Select(r =>
                    !string.IsNullOrEmpty(rejectExternalKey)
                    && string.Equals(
                        r.ExternalKey,
                        rejectExternalKey,
                        StringComparison.OrdinalIgnoreCase
                    )
                        ? new DataExchangeRowOutcome(
                            r.RowNumber,
                            false,
                            null,
                            false,
                            r.ExternalKey,
                            "ROW_REJECTED",
                            null,
                            "Simulated provider row rejection"
                        )
                        : new DataExchangeRowOutcome(
                            r.RowNumber,
                            true,
                            Guid.NewGuid(),
                            true,
                            r.ExternalKey,
                            null,
                            null,
                            null
                        )
                )
                .ToList();

            return ValueTask.FromResult(
                new DataExchangeChunkResult(
                    outcomes,
                    outcomes.Count(o => o.Success && o.WasCreated)
                )
            );
        }

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class CompetingOrphanRaceInterceptor(Action<DataTransferJob> onSavingFailedJob)
        : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result
        )
        {
            NotifyIfTransitioningToFailed(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            NotifyIfTransitioningToFailed(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void NotifyIfTransitioningToFailed(DbContext? context)
        {
            if (context is null)
                return;

            foreach (
                var entry in context
                    .ChangeTracker.Entries<DataTransferJob>()
                    .Where(e =>
                        e.State == EntityState.Modified
                        && e.Entity.Status == DataTransferJobStatus.Failed
                    )
                    .ToList()
            )
            {
                onSavingFailedJob(entry.Entity);
            }
        }
    }

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex MyRegex();
}
