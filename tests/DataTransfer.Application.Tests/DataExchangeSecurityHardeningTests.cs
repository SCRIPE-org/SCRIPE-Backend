using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using API.Controllers.DataTransfer;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Security regression tests covering queued Upsert revocation enforcement, fail-closed queued actor
/// revalidation, binary export idempotency cache exclusion, artifact expiry/scope/downgrade/audit/cache-control
/// enforcement, and concurrent-cancelled export blob cleanup.
/// </summary>
public sealed class DataExchangeSecurityHardeningTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ExecuteImport_QueuedUpsert_WhenUpdatePermissionRevokedBeforeWorkerRuns_FailsClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var sharedBlobs = new RecordingBlobStorage();
        var leaseId = Guid.NewGuid();

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, "Players", Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 100, 100));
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
                leaseId,
                ci.ArgAt<int>(2),
                100,
                100,
                null
            ));

        var enqueueUser = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ]
        );

        var provider = new RecordingPlayerProvider();
        var (enqueueOrch, dtDb, _) = CreateOrchestrator(
            dbName,
            enqueueUser,
            sharedBlobs,
            [provider],
            quotaCounter: quotaCounter
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nOmar\n"));
        var inspect = await enqueueOrch.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var enqueue = await enqueueOrch.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "players.csv",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Upsert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: [new("FullName", "FullName")],
                SheetMappings: null,
                RunInBackground: true
            )
        );
        enqueue.IsSuccess.Should().BeTrue();
        var jobId = enqueue.Value.JobId;

        // Revoke test.update in live server-side permission cache before background worker runs
        var userInfo = Substitute.For<IUserInfoResolver>();
        userInfo.IsActiveUserAsync(userId, Arg.Any<CancellationToken>()).Returns(true);
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "datatransfer.jobs.manage",
                    "datatransfer.jobs.view",
                    "test.import",
                    "test.create",
                    "test.view",
                }
            );
        permCache
            .GetRestrictedFieldsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, List<string>>());
        permCache
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());

        var (workerOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            sharedBlobs,
            [provider],
            quotaCounter: quotaCounter,
            userInfoResolver: userInfo,
            userPermissionCache: permCache
        );

        var processed = await workerOrch.ProcessSingleJobAsync(jobId);
        processed.Should().BeTrue(); // Claimed & failed at worker permission gate (not cancelled)
        provider.ExecuteChunkCalls.Should().Be(0);

        dtDb.ChangeTracker.Clear();
        var finalJob = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        finalJob.Status.Should().Be(DataTransferJobStatus.Failed);
        finalJob.ErrorSummary.Should().Contain("permission");
        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseId, 0, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(DataTransferJobKind.Import, true)]
    [InlineData(DataTransferJobKind.Export, true)]
    [InlineData(DataTransferJobKind.Import, false)]
    [InlineData(DataTransferJobKind.Export, false)]
    public async Task QueuedJob_WithoutOperationalActorProof_RefusesReplayAndReleasesOnlyTheOriginalLease(
        DataTransferJobKind kind,
        bool historical
    )
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var actor = new HardeningCurrentUser(
            tenantId,
            actorId,
            ["users.import", "users.export", "users.create", "users.update", "users.view"]
        );
        var snapshot = JsonSerializer
            .SerializeToNode(DataExchangeAmbientContext.Capture(actor), WebJson)!
            .AsObject();
        if (historical)
        {
            // Before the account split, identity.user and users.* described customer records.
            // Preserve the original wire flags in this fixture only.
            snapshot.Remove("isOperationalUser");
            snapshot.Remove("isSuperUser");
            snapshot.Remove("isSystemProtectedUser");
            snapshot["isAdmin"] = true;
            snapshot["isSuperAdmin"] = false;
            snapshot["isSystemProtectedAdmin"] = false;
        }
        else
        {
            snapshot["isOperationalUser"] = false;
        }

        var actorJson = snapshot.ToJsonString();
        var leaseId = Guid.NewGuid();
        var import = kind == DataTransferJobKind.Import;
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityKey = "identity.user",
            Kind = kind,
            ActorSnapshotJson = actorJson,
            QuotaLeaseId = import ? leaseId : null,
            QuotaResourceType = import ? "user" : null,
            ReservedQuotaSlots = import ? 1 : 0,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
        };
        await using var db = CreateDataTransferDb(dbName, actor);
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        // The same GUID may resolve to an active operator. Identity must be verified first.
        var users = Substitute.For<IUserInfoResolver>();
        users.IsActiveUserAsync(actorId, Arg.Any<CancellationToken>()).Returns(true);
        var provider = Substitute.For<IEntityDataExchangeProvider>();
        provider.EntityKey.Returns(job.EntityKey);
        var quota = Substitute.For<IQuotaCounterService>();
        var (worker, workerDb, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            new RecordingBlobStorage(),
            [provider],
            quotaCounter: quota,
            userInfoResolver: users
        );
        await using var workerContext = workerDb;
        provider.ClearReceivedCalls();

        (await worker.ProcessSingleJobAsync(job.Id)).Should().BeFalse();
        (await worker.ProcessSingleJobAsync(job.Id)).Should().BeFalse();
        users.ReceivedCalls().Should().BeEmpty();
        provider.ReceivedCalls().Should().BeEmpty();
        quota.ReceivedCalls().Should().HaveCount(import ? 1 : 0);
        if (import)
            await quota
                .Received(1)
                .ReconcileReservationLeaseAsync(leaseId, 0, Arg.Any<CancellationToken>());

        var persisted = await db.Jobs.AsNoTracking().SingleAsync(x => x.Id == job.Id);
        persisted.Status.Should().Be(DataTransferJobStatus.Failed);
        persisted.CommittedRows.Should().Be(0);
        persisted.ActorSnapshotJson.Should().Be(actorJson);
        persisted.EntityKey.Should().Be(job.EntityKey);
        persisted.ExportBlobKey.Should().BeNull();
    }

    [Fact]
    public async Task RevalidateQueuedActor_WhenRequiredSecurityResolversMissing_FailsClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var sharedBlobs = new RecordingBlobStorage();

        var enqueueUser = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ]
        );

        var provider = new RecordingPlayerProvider();
        var (enqueueOrch, dtDb, _) = CreateOrchestrator(
            dbName,
            enqueueUser,
            sharedBlobs,
            [provider]
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nTarek\n"));
        var inspect = await enqueueOrch.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );
        var enqueue = await enqueueOrch.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "players.csv",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: [new("FullName", "FullName")],
                SheetMappings: null,
                RunInBackground: true
            )
        );
        enqueue.IsSuccess.Should().BeTrue();
        var jobId = enqueue.Value.JobId;

        // 1. Missing IUserInfoResolver -> must fail closed (cannot skip active-user check)
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "test.import",
                    "test.create",
                    "test.view",
                }
            );
        var (missingUserInfoOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            sharedBlobs,
            [provider],
            userInfoResolver: null,
            userPermissionCache: permCache,
            omitDefaultSecurityResolvers: true
        );

        (await missingUserInfoOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);

        dtDb.ChangeTracker.Clear();
        var jobAfter1 = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        jobAfter1.Status.Should().Be(DataTransferJobStatus.Failed);

        // 2. Missing IUserPermissionCache -> must fail closed
        jobAfter1.Status = DataTransferJobStatus.Queued;
        jobAfter1.CompletedAtUtc = null;
        jobAfter1.ErrorSummary = null;
        jobAfter1.RowVersion = Guid.NewGuid().ToByteArray();
        await dtDb.SaveChangesAsync();

        var userInfo = Substitute.For<IUserInfoResolver>();
        userInfo.IsActiveUserAsync(userId, Arg.Any<CancellationToken>()).Returns(true);
        var (missingPermCacheOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            sharedBlobs,
            [provider],
            userInfoResolver: userInfo,
            userPermissionCache: null,
            omitDefaultSecurityResolvers: true
        );

        (await missingPermCacheOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);

        // 3. Membership context with missing ITenantMembershipContextResolver -> must fail closed
        var membershipUser = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.create",
                "test.view",
            ],
            isMembershipContext: true
        );
        var membershipSnapshot = DataExchangeAmbientContext.Capture(membershipUser)!;
        dtDb.ChangeTracker.Clear();
        jobAfter1 = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        jobAfter1.Status = DataTransferJobStatus.Queued;
        jobAfter1.CompletedAtUtc = null;
        jobAfter1.ErrorSummary = null;
        jobAfter1.ActorSnapshotJson = JsonSerializer.Serialize(membershipSnapshot, WebJson);
        jobAfter1.RowVersion = Guid.NewGuid().ToByteArray();
        await dtDb.SaveChangesAsync();

        var (missingMembershipOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            sharedBlobs,
            [provider],
            userInfoResolver: userInfo,
            userPermissionCache: permCache,
            membershipContextResolver: null,
            omitDefaultSecurityResolvers: true
        );

        (await missingMembershipOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);
    }

    [Fact]
    public void ExecuteDataExchangeExportCommand_DisablesIdempotencyResponseCaching()
    {
        var exportCmd = new ExecuteDataExchangeExportCommand(
            new DataExchangeExportRequestDto("crm.lead"),
            "idem-export-pii"
        );

        ((IIdempotentCommand)exportCmd).IsResponseCacheable.Should().BeFalse();
        ((IIdempotentCommand)exportCmd).BypassBusinessTransaction.Should().BeTrue();
    }

    [Fact]
    public async Task DownloadArtifactAsync_WhenJobExpired_ReturnsNotFoundFailure()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();
        var user = new HardeningCurrentUser(
            tenantId,
            userId,
            ["datatransfer.jobs.view", "test.export", "test.view"]
        );

        var (orch, dtDb, _) = CreateOrchestrator(
            dbName,
            user,
            blobs,
            [new RecordingPlayerProvider()]
        );

        var blobKey = $"export/{tenantId:N}/expired.xlsx";
        await blobs.UploadAsync("data-transfer", blobKey, new MemoryStream([1, 2, 3]));
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = blobKey,
            CreatedBy = userId,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5),
            ActorSnapshotJson = JsonSerializer.Serialize(
                DataExchangeAmbientContext.Capture(user),
                WebJson
            ),
        };
        dtDb.Jobs.Add(job);
        await dtDb.SaveChangesAsync();

        var res = await orch.DownloadArtifactAsync(job.Id, "export");
        res.IsFailure.Should().BeTrue();
        res.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task DownloadArtifactAsync_OnSuccess_LogsSecurityAuditEvent()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();
        var user = new HardeningCurrentUser(
            tenantId,
            userId,
            ["datatransfer.jobs.view", "test.export", "test.view"]
        );

        var (orch, dtDb, audit) = CreateOrchestrator(
            dbName,
            user,
            blobs,
            [new RecordingPlayerProvider()]
        );

        var blobKey = $"export/{tenantId:N}/valid.xlsx";
        await blobs.UploadAsync("data-transfer", blobKey, new MemoryStream([1, 2, 3]));
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = blobKey,
            CreatedBy = userId,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(6),
            ActorSnapshotJson = JsonSerializer.Serialize(
                DataExchangeAmbientContext.Capture(user),
                WebJson
            ),
        };
        dtDb.Jobs.Add(job);
        await dtDb.SaveChangesAsync();

        var res = await orch.DownloadArtifactAsync(job.Id, "export");
        res.IsSuccess.Should().BeTrue();
        await res.Value.Content.DisposeAsync();

        await audit
            .Received(1)
            .LogSecurityEventAsync(
                "DATA_EXCHANGE_ARTIFACT_DOWNLOAD",
                Arg.Is<string>(s => s.Contains("export", StringComparison.OrdinalIgnoreCase)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void DataTransferController_BinaryEndpoints_EnforceNoStoreResponseCache()
    {
        var controllerType = typeof(DataTransferController);
        string[] binaryEndpoints =
        [
            nameof(DataTransferController.DownloadTemplate),
            nameof(DataTransferController.ExecuteExport),
            nameof(DataTransferController.DownloadArtifact),
        ];

        foreach (var methodName in binaryEndpoints)
        {
            var method = controllerType.GetMethod(methodName);
            method.Should().NotBeNull();
            var attr = method!.GetCustomAttribute<ResponseCacheAttribute>();
            attr.Should()
                .NotBeNull(
                    $"{methodName} must set [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]"
                );
            attr!.NoStore.Should().BeTrue();
            attr.Location.Should().Be(ResponseCacheLocation.None);
        }
    }

    [Fact]
    public async Task DownloadArtifactAsync_EnforcesTeamBranchBoundGrantsAndCreatorDowngrade()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var peerUserId = Guid.NewGuid();
        var branchAId = Guid.NewGuid();
        var branchBId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();

        var blobKey = $"export/{tenantId:N}/scoped.xlsx";
        await blobs.UploadAsync("data-transfer", blobKey, new MemoryStream([1, 2, 3, 4]));

        var creatorAtExportTime = new HardeningCurrentUser(
            tenantId,
            creatorId,
            ["datatransfer.jobs.view", "test.export", "test.view"],
            permissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = "own_tenant",
                ["test.view"] = "own_tenant",
            },
            permissionRecordScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = RecordScopeNames.TenantAll,
                ["test.view"] = RecordScopeNames.TenantAll,
            },
            boundGrants:
            [
                new BoundGrant(
                    "test.export",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.Branch,
                    new OrgConstraintSet(new HashSet<Guid> { branchAId, branchBId }),
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "MGR",
                        tenantId
                    )
                ),
                new BoundGrant(
                    "test.view",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.Branch,
                    new OrgConstraintSet(new HashSet<Guid> { branchAId, branchBId }),
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "MGR",
                        tenantId
                    )
                ),
            ]
        );

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = blobKey,
            CreatedBy = creatorId,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(12),
            ActorSnapshotJson = JsonSerializer.Serialize(
                DataExchangeAmbientContext.Capture(creatorAtExportTime),
                WebJson
            ),
        };

        // 1. Peer user with "team" scope trying to download creator's export -> 403 Forbidden
        var teamPeer = new HardeningCurrentUser(
            tenantId,
            peerUserId,
            ["datatransfer.jobs.view", "test.export", "test.view"],
            permissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.view"] = "team",
            },
            permissionRecordScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = RecordScopeNames.Team,
                ["test.view"] = RecordScopeNames.Team,
            }
        );
        var (teamOrch, dtDb, _) = CreateOrchestrator(
            dbName,
            teamPeer,
            blobs,
            [new RecordingPlayerProvider()]
        );
        dtDb.Jobs.Add(job);
        await dtDb.SaveChangesAsync();

        var teamRes = await teamOrch.DownloadArtifactAsync(job.Id, "export");
        teamRes.IsFailure.Should().BeTrue();
        teamRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // 2. Creator downgraded from TenantAll to Own/Team -> 403 Forbidden even on own job!
        var downgradedCreatorRecordScope = new HardeningCurrentUser(
            tenantId,
            creatorId,
            ["datatransfer.jobs.view", "test.export", "test.view"],
            permissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = "own_tenant",
                ["test.view"] = "own_tenant",
            },
            permissionRecordScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = RecordScopeNames.Team,
                ["test.view"] = RecordScopeNames.Team,
            }
        );
        var (downgradedScopeOrch, _, _) = CreateOrchestrator(
            dbName,
            downgradedCreatorRecordScope,
            blobs,
            [new RecordingPlayerProvider()]
        );
        var downgradedRes = await downgradedScopeOrch.DownloadArtifactAsync(job.Id, "export");
        downgradedRes.IsFailure.Should().BeTrue();
        downgradedRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // 3. Creator downgraded from Branch [A, B] to Branch [A] only -> 403 Forbidden!
        var downgradedBranchUser = new HardeningCurrentUser(
            tenantId,
            creatorId,
            ["datatransfer.jobs.view", "test.export", "test.view"],
            permissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = "own_tenant",
                ["test.view"] = "own_tenant",
            },
            permissionRecordScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.export"] = RecordScopeNames.TenantAll,
                ["test.view"] = RecordScopeNames.TenantAll,
            },
            boundGrants:
            [
                new BoundGrant(
                    "test.export",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.Branch,
                    new OrgConstraintSet(new HashSet<Guid> { branchAId }),
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "MGR",
                        tenantId
                    )
                ),
                new BoundGrant(
                    "test.view",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.Branch,
                    new OrgConstraintSet(new HashSet<Guid> { branchAId }),
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "MGR",
                        tenantId
                    )
                ),
            ]
        );
        var (downgradedBranchOrch, _, _) = CreateOrchestrator(
            dbName,
            downgradedBranchUser,
            blobs,
            [new RecordingPlayerProvider()]
        );
        var branchRes = await downgradedBranchOrch.DownloadArtifactAsync(job.Id, "export");
        branchRes.IsFailure.Should().BeTrue();
        branchRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task ExecuteExportJob_WhenConcurrentlyCancelledBeforeSave_DeletesUploadedExportBlob()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();
        var user = new HardeningCurrentUser(
            tenantId,
            userId,
            ["datatransfer.jobs.manage", "datatransfer.jobs.view", "test.export", "test.view"]
        );

        var (enqueueOrch, dtDb, _) = CreateOrchestrator(
            dbName,
            user,
            blobs,
            [new RecordingPlayerProvider()]
        );
        var enqueued = await enqueueOrch.EnqueueExportAsync(
            new DataExchangeExportRequestDto("test.player", "xlsx", "en")
        );
        enqueued.IsSuccess.Should().BeTrue();
        var jobId = enqueued.Value.Id;

        // Simulate concurrent cancel arriving during UploadAsync (after IsCancellationRequestedAsync check, before TrySaveJobMutationAsync)
        blobs.OnAfterUpload = (_, _) =>
        {
            using var sideDb = CreateDataTransferDb(dbName, user);
            var j = sideDb.Jobs.IgnoreQueryFilters().Single(x => x.Id == jobId);
            j.Status = DataTransferJobStatus.Cancelled;
            j.CompletedAtUtc = DateTime.UtcNow;
            j.RowVersion = Guid.NewGuid().ToByteArray();
            sideDb.SaveChanges();
        };

        var userInfo = Substitute.For<IUserInfoResolver>();
        userInfo.IsActiveUserAsync(userId, Arg.Any<CancellationToken>()).Returns(true);
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "datatransfer.jobs.manage",
                    "datatransfer.jobs.view",
                    "test.export",
                    "test.view",
                }
            );
        permCache
            .GetRestrictedFieldsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, List<string>>());
        permCache
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>());

        var (workerOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [new RecordingPlayerProvider()],
            userInfoResolver: userInfo,
            userPermissionCache: permCache
        );

        await workerOrch.ProcessSingleJobAsync(jobId);

        dtDb.ChangeTracker.Clear();
        var finalJob = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        finalJob.Status.Should().Be(DataTransferJobStatus.Cancelled);
        finalJob.ExportBlobKey.Should().BeNull();

        blobs.CountRemainingBlobs("data-transfer", "export/").Should().Be(0);
    }

    [Fact]
    public async Task RevalidateQueuedActor_SuspendedOrInactiveTenant_RevokedAccount_AndRevokedPat_AllFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var patId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();

        var patUser = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ],
            isPersonalAccessToken: true,
            patId: patId
        );

        var provider = new RecordingPlayerProvider();
        var (enqueueOrch, dtDb, _) = CreateOrchestrator(dbName, patUser, blobs, [provider]);

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nHossam\n"));
        var inspect = await enqueueOrch.InspectUploadAsync("test.player", csv, "p.csv", false);
        var enqueue = await enqueueOrch.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "p.csv",
                "test.player",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                [new("FullName", "FullName")],
                null,
                RunInBackground: true
            )
        );
        enqueue.IsSuccess.Should().BeTrue();
        var jobId = enqueue.Value.JobId;

        var userInfo = Substitute.For<IUserInfoResolver>();
        userInfo.IsActiveUserAsync(userId, Arg.Any<CancellationToken>()).Returns(true);
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "datatransfer.jobs.manage",
                    "datatransfer.jobs.view",
                    "test.import",
                    "test.create",
                    "test.update",
                    "test.view",
                }
            );

        // 1. Suspended tenant -> must deny
        var suspendedTenantResolver = Substitute.For<ITenantInfoResolver>();
        suspendedTenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Suspended",
                    "SUSP",
                    IsActive: true,
                    IsSuspended: true
                )
            );

        var (suspOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [provider],
            userInfoResolver: userInfo,
            userPermissionCache: permCache,
            tenantInfoResolver: suspendedTenantResolver
        );
        (await suspOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);

        // Re-queue job for check 2
        dtDb.ChangeTracker.Clear();
        var jobRow = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        jobRow.Status = DataTransferJobStatus.Queued;
        jobRow.CompletedAtUtc = null;
        jobRow.ErrorSummary = null;
        jobRow.RowVersion = Guid.NewGuid().ToByteArray();
        await dtDb.SaveChangesAsync();

        // 2. Account revoked after job creation -> must deny
        var activeTenantResolver = Substitute.For<ITenantInfoResolver>();
        activeTenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(tenantId, "Active", "ACT", IsActive: true, IsSuspended: false)
            );
        var revokedAccountCache = Substitute.For<IAccountRevocationCache>();
        revokedAccountCache
            .IsTokenRevokedAsync(userId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var (revokedOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [provider],
            userInfoResolver: userInfo,
            userPermissionCache: permCache,
            tenantInfoResolver: activeTenantResolver,
            accountRevocationCache: revokedAccountCache
        );
        (await revokedOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);

        // Re-queue job for check 3
        dtDb.ChangeTracker.Clear();
        jobRow = await dtDb.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        jobRow.Status = DataTransferJobStatus.Queued;
        jobRow.CompletedAtUtc = null;
        jobRow.ErrorSummary = null;
        jobRow.RowVersion = Guid.NewGuid().ToByteArray();
        await dtDb.SaveChangesAsync();

        // 3. PAT revoked -> must deny
        var nonRevokedAccountCache = Substitute.For<IAccountRevocationCache>();
        nonRevokedAccountCache
            .IsTokenRevokedAsync(userId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var revokedPatAuth = Substitute.For<IPersonalAccessTokenAuthenticator>();
        revokedPatAuth.IsTokenActiveAsync(patId, Arg.Any<CancellationToken>()).Returns(false);

        var (patRevokedOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [provider],
            userInfoResolver: userInfo,
            userPermissionCache: permCache,
            tenantInfoResolver: activeTenantResolver,
            accountRevocationCache: nonRevokedAccountCache,
            patAuthenticator: revokedPatAuth
        );
        (await patRevokedOrch.ProcessSingleJobAsync(jobId)).Should().BeFalse();
        provider.ExecuteChunkCalls.Should().Be(0);
    }

    [Fact]
    public async Task RevalidateQueuedActor_RefreshesLiveRecordScopesAndBoundGrantsWithoutWidening()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();

        var actorAtEnqueue = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ],
            permissionRecordScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["test.create"] = RecordScopeNames.TenantAll,
            },
            boundGrants:
            [
                new BoundGrant(
                    "test.create",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.TenantAll,
                    OrgConstraintSet.Unrestricted,
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "USER",
                        tenantId
                    )
                ),
            ]
        );

        IReadOnlyDictionary<string, string>? observedRecordScopes = null;
        IReadOnlyList<BoundGrant>? observedBoundGrants = null;

        var provider = new RecordingPlayerProvider(onExecuteChunk: () =>
        {
            observedRecordScopes = DataExchangeAmbientContext.Current?.PermissionRecordScopes;
            observedBoundGrants = DataExchangeAmbientContext.Current?.BoundGrants;
        });

        var (enqueueOrch, _, _) = CreateOrchestrator(dbName, actorAtEnqueue, blobs, [provider]);
        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nKareem\n"));
        var inspect = await enqueueOrch.InspectUploadAsync("test.player", csv, "p.csv", false);
        var enqueue = await enqueueOrch.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "p.csv",
                "test.player",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                [new("FullName", "FullName")],
                null,
                RunInBackground: true
            )
        );
        enqueue.IsSuccess.Should().BeTrue();
        var jobId = enqueue.Value.JobId;

        // Downgrade live record scope & BoundGrants in cache before worker runs
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "datatransfer.jobs.manage",
                    "datatransfer.jobs.view",
                    "test.import",
                    "test.create",
                    "test.update",
                    "test.view",
                }
            );
        permCache
            .GetPermissionRecordScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["test.create"] = RecordScopeNames.Own,
                }
            );
        permCache
            .GetBoundGrantsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([
                new BoundGrant(
                    "test.create",
                    TenantBinding.Exact(tenantId),
                    RecordScopeKind.Own,
                    OrgConstraintSet.Unrestricted,
                    ResourceConstraintSet.Unrestricted,
                    new GrantProvenance(
                        GrantSourceKind.RolePermission,
                        Guid.NewGuid(),
                        "REP",
                        tenantId
                    )
                ),
            ]);

        var (workerOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [provider],
            userPermissionCache: permCache
        );
        var processed = await workerOrch.ProcessSingleJobAsync(jobId);
        processed.Should().BeTrue();

        observedRecordScopes.Should().NotBeNull();
        observedRecordScopes!["test.create"].Should().Be(RecordScopeNames.Own);
        observedBoundGrants.Should().NotBeNull();
        observedBoundGrants!.Should().ContainSingle(g => g.RecordScope == RecordScopeKind.Own);
    }

    [Fact]
    public async Task ExecuteImportAndExport_InvokeProvidersWithTenantScopedRlsNotDataExchangeElevation()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();
        var rlsElevation = new RlsElevationScope(NullLogger<RlsElevationScope>.Instance);

        var observedReasons = new List<RlsElevationReason>();
        var provider = new RecordingPlayerProvider(
            onExecuteChunk: () => observedReasons.Add(rlsElevation.CurrentReason),
            onExport: () => observedReasons.Add(rlsElevation.CurrentReason)
        );

        var user = new HardeningCurrentUser(
            tenantId,
            userId,
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "test.import",
                "test.export",
                "test.create",
                "test.update",
                "test.view",
            ]
        );

        var (orch, _, _) = CreateOrchestrator(
            dbName,
            user,
            blobs,
            [provider],
            rlsElevation: rlsElevation
        );

        // 1. Queued import processed inside worker (simulating BackgroundJob outer elevation)
        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nSherif\n"));
        var inspect = await orch.InspectUploadAsync("test.player", csv, "p.csv", false);
        var enqueueImport = await orch.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "p.csv",
                "test.player",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                [new("FullName", "FullName")],
                null,
                RunInBackground: true
            )
        );
        enqueueImport.IsSuccess.Should().BeTrue();

        var workerPermCache = Substitute.For<IUserPermissionCache>();
        workerPermCache
            .GetPermissionsAsync(user.Id!.Value, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(user.Permissions, StringComparer.OrdinalIgnoreCase));

        var (workerOrch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [provider],
            userPermissionCache: workerPermCache,
            rlsElevation: rlsElevation
        );

        using (rlsElevation.Begin(RlsElevationReason.BackgroundJob, "TestWorkerOuterScope"))
        {
            await workerOrch.ProcessSingleJobAsync(enqueueImport.Value.JobId);
        }

        // 2. Sync export
        var syncExport = await orch.ExecuteExportAsync(
            new DataExchangeExportRequestDto("test.player", "csv", "en")
        );
        syncExport.IsSuccess.Should().BeTrue();

        // 3. Queued background export
        var enqueueExport = await orch.EnqueueExportAsync(
            new DataExchangeExportRequestDto("test.player", "csv", "en")
        );
        enqueueExport.IsSuccess.Should().BeTrue();
        using (rlsElevation.Begin(RlsElevationReason.BackgroundJob, "TestWorkerOuterScope"))
        {
            await workerOrch.ProcessSingleJobAsync(enqueueExport.Value.Id);
        }

        observedReasons.Should().HaveCount(3);
        observedReasons.Should().OnlyContain(r => r == RlsElevationReason.None);
        rlsElevation.CurrentReason.Should().Be(RlsElevationReason.None);
    }

    [Fact]
    public async Task CleanupExpiredArtifactsAsync_DeletesAbandonedStagingBlobsOlderThanRetention_WhilePreservingActiveJobAndFreshStagingBlobs()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();

        var abandonedKey = $"staging/{tenantId:N}/{Guid.NewGuid():N}.xlsx";
        var freshKey = $"staging/{tenantId:N}/{Guid.NewGuid():N}.xlsx";
        var activeJobStagingKey = $"staging/{tenantId:N}/{Guid.NewGuid():N}.xlsx";

        await blobs.UploadAsync("data-transfer", abandonedKey, new MemoryStream([1, 2]));
        await blobs.UploadAsync("data-transfer", freshKey, new MemoryStream([3, 4]));
        await blobs.UploadAsync("data-transfer", activeJobStagingKey, new MemoryStream([5, 6]));

        blobs.SetLastModifiedUtc(abandonedKey, DateTimeOffset.UtcNow.AddHours(-3));
        blobs.SetLastModifiedUtc(freshKey, DateTimeOffset.UtcNow.AddMinutes(-30));
        blobs.SetLastModifiedUtc(activeJobStagingKey, DateTimeOffset.UtcNow.AddHours(-3));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["DataTransfer:StagingRetentionHours"] = "2" }
            )
            .Build();

        var (orch, dtDb, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [new RecordingPlayerProvider()],
            configuration: config
        );

        // Active non-expired queued job referencing activeJobStagingKey must NOT lose its SourceBlobKey
        dtDb.Jobs.Add(
            new DataTransferJob
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                Status = DataTransferJobStatus.Queued,
                SourceBlobKey = activeJobStagingKey,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(20),
            }
        );
        await dtDb.SaveChangesAsync();

        var cleaned = await orch.CleanupExpiredArtifactsAsync();
        cleaned.Should().BeGreaterThanOrEqualTo(1);

        (await blobs.ExistsAsync("data-transfer", abandonedKey)).Should().BeFalse();
        (await blobs.ExistsAsync("data-transfer", freshKey)).Should().BeTrue();
        (await blobs.ExistsAsync("data-transfer", activeJobStagingKey)).Should().BeTrue();
    }

    [Fact]
    public async Task CleanupExpiredArtifactsAsync_OrdersByExpiresAtUtcThenIdBeforeTake100_WithoutRowLimitingWarning()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");
        var blobs = new RecordingBlobStorage();
        var now = DateTime.UtcNow;

        var strictDb = new PostgreSqlDataTransferDbContext(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase(dbName)
                .ConfigureWarnings(w =>
                    w.Throw(
                        Microsoft
                            .EntityFrameworkCore
                            .Diagnostics
                            .CoreEventId
                            .RowLimitingOperationWithoutOrderByWarning
                    )
                )
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            new UnauthenticatedWorkerUser()
        );

        var (orch, _, _) = CreateOrchestrator(
            dbName,
            new UnauthenticatedWorkerUser(),
            blobs,
            [new RecordingPlayerProvider()],
            dbOverride: strictDb
        );

        var expectedRemaining = new List<Guid>();
        for (var i = 0; i < 102; i++)
        {
            var id = Guid.NewGuid();
            var key = $"exports/{tenantId:N}/{id:N}.xlsx";
            await blobs.UploadAsync("data-transfer", key, new MemoryStream([1, 2, 3]));
            strictDb.Jobs.Add(
                new DataTransferJob
                {
                    Id = id,
                    TenantId = tenantId,
                    Kind = DataTransferJobKind.Export,
                    EntityKey = "test.player",
                    Status = DataTransferJobStatus.Completed,
                    ExportBlobKey = key,
                    ExpiresAtUtc = now.AddMinutes(-200 + i),
                }
            );
            if (i >= 100)
                expectedRemaining.Add(id);
        }
        await strictDb.SaveChangesAsync();

        var cleaned = await orch.CleanupExpiredArtifactsAsync();
        cleaned.Should().Be(100);

        var remainingWithBlobs = await strictDb
            .Jobs.IgnoreQueryFilters()
            .Where(j => j.ExportBlobKey != null)
            .Select(j => j.Id)
            .ToListAsync();
        remainingWithBlobs.Should().BeEquivalentTo(expectedRemaining);
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────

    private static PostgreSqlDataTransferDbContext CreateDataTransferDb(
        string dbName,
        ICurrentUser currentUser
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        IAuditService AuditService
    ) CreateOrchestrator(
        string dbName,
        ICurrentUser currentUser,
        RecordingBlobStorage blobs,
        IEnumerable<IEntityDataExchangeProvider> providers,
        IQuotaCounterService? quotaCounter = null,
        IUserInfoResolver? userInfoResolver = null,
        IUserPermissionCache? userPermissionCache = null,
        ITenantMembershipContextResolver? membershipContextResolver = null,
        bool omitDefaultSecurityResolvers = false,
        ITenantInfoResolver? tenantInfoResolver = null,
        IAccountRevocationCache? accountRevocationCache = null,
        IScopeGrantResolver? scopeGrantResolver = null,
        IPersonalAccessTokenAuthenticator? patAuthenticator = null,
        IRlsElevationScope? rlsElevation = null,
        IConfiguration? configuration = null,
        PostgreSqlDataTransferDbContext? dbOverride = null
    )
    {
        var db = dbOverride ?? CreateDataTransferDb(dbName, currentUser);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var effectiveQuota = quotaCounter ?? Substitute.For<IQuotaCounterService>();
        if (quotaCounter is null)
        {
            effectiveQuota
                .GetQuotaStatusAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
            effectiveQuota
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

        var audit = Substitute.For<IAuditService>();

        if (!omitDefaultSecurityResolvers)
        {
            if (userInfoResolver is null)
            {
                userInfoResolver = Substitute.For<IUserInfoResolver>();
                userInfoResolver
                    .IsActiveUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(true);
            }
            if (userPermissionCache is null)
            {
                userPermissionCache = Substitute.For<IUserPermissionCache>();
                userPermissionCache
                    .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            }
            if (tenantInfoResolver is null)
            {
                tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
                tenantInfoResolver
                    .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(ci => new TenantBasicInfo(
                        ci.ArgAt<Guid>(0),
                        "Test Tenant",
                        "TEST",
                        IsActive: true,
                        IsSuspended: false
                    ));
            }
            if (accountRevocationCache is null)
            {
                accountRevocationCache = Substitute.For<IAccountRevocationCache>();
                accountRevocationCache
                    .IsTokenRevokedAsync(
                        Arg.Any<Guid>(),
                        Arg.Any<DateTime>(),
                        Arg.Any<CancellationToken>()
                    )
                    .Returns(false);
                accountRevocationCache
                    .IsJtiRevokedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(false);
            }
        }

        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobs,
            currentUser,
            featureChecker,
            effectiveQuota,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            audit,
            NullLogger<DataExchangeOrchestrator>.Instance,
            userInfoResolver: userInfoResolver,
            userPermissionCache: userPermissionCache,
            membershipContextResolver: membershipContextResolver,
            rlsElevation: rlsElevation,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache,
            scopeGrantResolver: scopeGrantResolver,
            patAuthenticator: patAuthenticator,
            configuration: configuration
        );

        return (orchestrator, db, audit);
    }

    private sealed class RecordingPlayerProvider(
        Action? onExecuteChunk = null,
        Action? onExport = null
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.player";
        public int ExecuteChunkCalls { get; private set; }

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
                    "Player entity",
                    "كيان اللاعب",
                    "TestModule.Enabled",
                    "TestModule.BulkImport",
                    "test.import",
                    "test.export",
                    "test.create",
                    "test.update",
                    "test.view",
                    "Players",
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
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String,
                            IsRequired: true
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
            onExecuteChunk?.Invoke();
            ExecuteChunkCalls++;
            var outcomes = rows.Select(r => new DataExchangeRowOutcome(
                    r.RowNumber,
                    true,
                    Guid.NewGuid(),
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
            onExport?.Invoke();
            await Task.CompletedTask;
            yield return new Dictionary<string, string?> { ["FullName"] = "Sample Player" };
        }
    }

    private sealed class RecordingBlobStorage : IBlobStorage
    {
        private readonly ConcurrentDictionary<(string Container, string Key), byte[]> _blobs =
            new();
        private readonly ConcurrentDictionary<
            (string Container, string Key),
            DateTimeOffset
        > _timestamps = new();
        public Action<string, string>? OnAfterUpload { get; set; }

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
            _timestamps[(container, fileName)] = DateTimeOffset.UtcNow;
            OnAfterUpload?.Invoke(container, fileName);
            return $"{container}/{fileName}";
        }

        public void SetLastModifiedUtc(
            string fileName,
            DateTimeOffset timestamp,
            string container = "data-transfer"
        ) => _timestamps[(container, fileName)] = timestamp;

        public Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
            string container,
            string? prefix = null,
            CancellationToken ct = default
        )
        {
            var items = _blobs
                .Keys.Where(k =>
                    k.Container == container
                    && (
                        string.IsNullOrEmpty(prefix)
                        || k.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    )
                )
                .Select(k => new BlobObjectSummary(
                    k.Key,
                    _timestamps.TryGetValue(k, out var ts) ? ts : DateTimeOffset.UtcNow
                ))
                .ToList();
            return Task.FromResult<IReadOnlyList<BlobObjectSummary>>(items);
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

        public int CountRemainingBlobs(string container, string prefix) =>
            _blobs.Keys.Count(k =>
                k.Container == container
                && k.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            );
    }

    private sealed class HardeningCurrentUser : ICurrentUser
    {
        private readonly Guid _tenantId;
        private readonly Guid _userId;
        private readonly HashSet<string> _permissions;
        private readonly bool _isMembership;
        private readonly bool _isPat;
        private readonly Guid? _patId;

        public HardeningCurrentUser(
            Guid tenantId,
            Guid userId,
            IEnumerable<string> permissions,
            IReadOnlyDictionary<string, string>? permissionScopes = null,
            IReadOnlyDictionary<string, string>? permissionRecordScopes = null,
            IReadOnlyList<BoundGrant>? boundGrants = null,
            bool isMembershipContext = false,
            bool isPersonalAccessToken = false,
            Guid? patId = null
        )
        {
            _tenantId = tenantId;
            _userId = userId;
            _permissions = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
            PermissionScopes =
                permissionScopes
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            PermissionRecordScopes =
                permissionRecordScopes
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            BoundGrants = boundGrants ?? Array.Empty<BoundGrant>();
            _isMembership = isMembershipContext;
            _isPat = isPersonalAccessToken;
            _patId = patId;
        }

        public Guid? Id => _userId;
        public string? Username => "hardening-actor";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public bool IsPersonalAccessToken => _isPat;
        public Guid? TenantId => _tenantId;
        public Guid? ClaimTenantId => _tenantId;
        public string? TenantHierarchyPath => $"/{_tenantId}/";
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => _tenantId;
        public bool IsMembershipContext => _isMembership;
        public Guid? EffectiveTenantId => _tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => _permissions;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyDictionary<string, string> PermissionScopes { get; }
        public IReadOnlyDictionary<string, string> PermissionRecordScopes { get; }
        public IReadOnlyList<BoundGrant> BoundGrants { get; }
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "HardeningTests";

        public bool HasPermission(string permission) => _permissions.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            targetTenantId == _tenantId && HasPermission(permission);

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == _tenantId;

        public bool HasRole(string role) => role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) =>
            claimType switch
            {
                "auth_method" => _isPat ? "pat" : null,
                "pat_id" => _patId?.ToString(),
                _ => null,
            };
    }

    private sealed class UnauthenticatedWorkerUser : ICurrentUser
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
}
