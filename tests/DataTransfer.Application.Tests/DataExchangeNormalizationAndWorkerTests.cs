using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using DataTransfer.Application.Validators;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Providers;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeNormalizationAndWorkerTests
{
    [Fact]
    public void ValidateAndNormalizeRow_CurrencyAccountingAndArabicNumbers_RespectsTransformRules()
    {
        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["Amount"] = new(
                "Amount",
                "Amount",
                "المبلغ",
                DataExchangeColumnType.Decimal,
                IsRequired: true
            ),
            ["EuroAmount"] = new(
                "EuroAmount",
                "Euro Amount",
                "المبلغ باليورو",
                DataExchangeColumnType.Decimal,
                IsRequired: false,
                IsNullable: true
            ),
            ["Points"] = new(
                "Points",
                "Points",
                "النقاط",
                DataExchangeColumnType.Int,
                IsRequired: true
            ),
            ["AdjustedBalance"] = new(
                "AdjustedBalance",
                "Adjusted Balance",
                "الرصيد المعدل",
                DataExchangeColumnType.Int,
                IsRequired: true
            ),
        };

        var rule = new DataExchangeTransformRule(
            StripCurrencyAndGrouping: true,
            ConvertAccountingNegatives: true
        );

        DataExchangeColumnMapping[] mappings =
        [
            new("Amount", "Amount", rule),
            new("EuroAmount", "EuroAmount", rule),
            new("Points", "Points", rule),
            new("AdjustedBalance", "AdjustedBalance", rule),
        ];

        var rawCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Amount"] = "SAR (1,250.50)",
            ["EuroAmount"] = "1.250,75",
            ["Points"] = "١٬٥٠٠",
            ["AdjustedBalance"] = "(250)",
        };

        var errors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            2,
            rawCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var normalized
        );

        errors.Should().BeEmpty();
        normalized["Amount"].Should().Be("-1250.50");
        normalized["EuroAmount"].Should().Be("1250.75");
        normalized["Points"].Should().Be("1500");
        normalized["AdjustedBalance"].Should().Be("-250");
    }

    [Fact]
    public void ValidateAndNormalizeRow_NullPlaceholders_FlowAsNullForOptionalAndRejectForRequired()
    {
        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["RequiredName"] = new(
                "RequiredName",
                "Required Name",
                "الاسم المطلوب",
                DataExchangeColumnType.String,
                IsRequired: true
            ),
            ["OptionalBudget"] = new(
                "OptionalBudget",
                "Optional Budget",
                "الميزانية",
                DataExchangeColumnType.Decimal,
                IsRequired: false,
                IsNullable: true
            ),
            ["OptionalJoinedAt"] = new(
                "OptionalJoinedAt",
                "Joined At",
                "تاريخ الانضمام",
                DataExchangeColumnType.Date,
                IsRequired: false,
                IsNullable: true
            ),
            ["OptionalNote"] = new(
                "OptionalNote",
                "Note",
                "ملاحظة",
                DataExchangeColumnType.String,
                IsRequired: false,
                IsNullable: true
            ),
        };

        DataExchangeColumnMapping[] mappings =
        [
            new("RequiredName", "RequiredName"),
            new("OptionalBudget", "OptionalBudget"),
            new("OptionalJoinedAt", "OptionalJoinedAt"),
            new("OptionalNote", "OptionalNote"),
        ];

        var rawCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["RequiredName"] = "N/A",
            ["OptionalBudget"] = "—",
            ["OptionalJoinedAt"] = "غير متاح",
            ["OptionalNote"] = "null",
        };

        var errors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            3,
            rawCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var normalized
        );

        var err = errors.Should().ContainSingle().Subject;
        err.ColumnKey.Should().Be("RequiredName");
        err.ErrorCode.Should().Be("REQUIRED_VALUE_MISSING");
        normalized.Should().ContainKey("OptionalBudget").WhoseValue.Should().BeNull();
        normalized.Should().ContainKey("OptionalJoinedAt").WhoseValue.Should().BeNull();
        normalized.Should().ContainKey("OptionalNote").WhoseValue.Should().BeNull();
    }

    [Fact]
    public void ValidateAndNormalizeRow_PhoneAndEmailTransforms_NormalizeAndEnforceValidationAndPostNormalizedLength()
    {
        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["Phone"] = new(
                "Phone",
                "Phone",
                "الهاتف",
                DataExchangeColumnType.Phone,
                IsRequired: true,
                MaxLength: 16
            ),
            ["Email"] = new(
                "Email",
                "Email",
                "البريد الإلكتروني",
                DataExchangeColumnType.Email,
                IsRequired: true,
                MaxLength: 20
            ),
        };

        var phoneTransform = new DataExchangeTransformRule(DefaultCountryDialCode: "+20");
        var emailTransform = new DataExchangeTransformRule(NormalizeEmailAddress: true);

        DataExchangeColumnMapping[] mappings =
        [
            new("Phone", "Phone", phoneTransform),
            new("Email", "Email", emailTransform),
        ];

        // Local Egyptian phone + mailto display email whose raw string exceeds MaxLength=20
        // but normalizes to "ahmed@club.eg" (13 chars <= 20)
        var validCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Phone"] = "٠١٠٠ ١٢٣ ٤٥٦٧",
            ["Email"] = "Ahmed Hassan <AHMED@CLUB.EG>",
        };

        var validErrors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            2,
            validCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var validNormalized
        );

        validErrors.Should().BeEmpty();
        validNormalized["Phone"].Should().Be("+201001234567");
        validNormalized["Email"].Should().Be("ahmed@club.eg");

        // Pre-dial-code minimum 6-digit guard: "1234" + "+20" must still fail INVALID_PHONE
        var shortPhoneCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Phone"] = "1234",
            ["Email"] = "mailto:Captain@Club.EG",
        };

        var shortPhoneErrors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            3,
            shortPhoneCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var shortPhoneNormalized
        );

        shortPhoneErrors
            .Should()
            .ContainSingle(e => e.ColumnKey == "Phone" && e.ErrorCode == "INVALID_PHONE");
        shortPhoneNormalized["Email"].Should().Be("captain@club.eg");

        // Scientific notation Excel corruption remains blocked
        var sciCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Phone"] = "2.01E+11",
            ["Email"] = "very.long.normalized.address@club.eg",
        };

        var sciErrors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            4,
            sciCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out _
        );

        sciErrors
            .Should()
            .Contain(e =>
                e.ColumnKey == "Phone" && e.ErrorCode == "SCIENTIFIC_NOTATION_CORRUPTION"
            );
        sciErrors
            .Should()
            .Contain(e => e.ColumnKey == "Email" && e.ErrorCode == "MAX_LENGTH_EXCEEDED");
    }

    [Fact]
    public void ValidateAndNormalizeRow_EnumTokenKeyAndMultiValueDelimiter_NormalizeAndDeduplicate()
    {
        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["Stage"] = new(
                "Stage",
                "Stage",
                "المرحلة",
                DataExchangeColumnType.Enum,
                IsRequired: true,
                AllowedValues: ["InProgress", "Completed", "OnHold"]
            ),
            ["AgeGroups"] = new(
                "AgeGroups",
                "Age Groups",
                "الفئات العمرية",
                DataExchangeColumnType.String,
                IsRequired: true,
                MaxLength: 12
            ),
        };

        DataExchangeColumnMapping[] mappings =
        [
            new("Stage", "Stage"),
            new("AgeGroups", "AgeGroups", new DataExchangeTransformRule(MultiValueDelimiter: ";")),
        ];

        // Raw AgeGroups is 25 chars (exceeds MaxLength=12), deduplicates to "U14;U16;U18" (11 chars <= 12)
        var rawCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Stage"] = "in_progress",
            ["AgeGroups"] = "U14 ; u14 ; U16 ;  ; U18",
        };

        var errors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            2,
            rawCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var normalized
        );

        errors.Should().BeEmpty();
        normalized["Stage"].Should().Be("InProgress");
        normalized["AgeGroups"].Should().Be("U14;U16;U18");

        // Delimiter-only text on a required multi-value field rejects as REQUIRED_VALUE_MISSING
        var emptyMultiCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Stage"] = "on-hold",
            ["AgeGroups"] = " ; ; ",
        };

        var emptyErrors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            3,
            emptyMultiCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out var emptyNormalized
        );

        emptyNormalized["Stage"].Should().Be("OnHold");
        emptyErrors
            .Should()
            .ContainSingle(e =>
                e.ColumnKey == "AgeGroups" && e.ErrorCode == "REQUIRED_VALUE_MISSING"
            );
    }

    [Fact]
    public void DataTransferMenuProvider_RegistersAllThreeDataExchangeAdminRoutes()
    {
        var provider = new DataTransferMenuProvider();

        provider.ModuleName.Should().Be("DataTransfer");
        provider.Workspace.Key.Should().Be("admin");

        var rootGroup = provider.GetMenuItems().Should().ContainSingle().Subject;
        rootGroup.Slug.Should().Be("data-transfer-group");
        rootGroup.FeatureFlag.Should().Be("DataTransfer.Access");
        rootGroup.Resource.Should().Be("datatransfer.jobs.view");
        rootGroup.RequiresTenantContext.Should().BeTrue();
        rootGroup.Children.Should().HaveCount(3);

        var entities = rootGroup.Children![0];
        entities.Slug.Should().Be("data-transfer-entities");
        entities.Route.Should().Be("/data-exchange");
        entities.Icon.Should().Be("Database");
        entities.Resource.Should().Be("datatransfer.jobs.view");
        entities.FeatureFlag.Should().Be("DataTransfer.Access");
        entities.SortOrder.Should().Be(1);
        entities.RequiresTenantContext.Should().BeTrue();

        var jobs = rootGroup.Children[1];
        jobs.Slug.Should().Be("data-transfer-jobs");
        jobs.Route.Should().Be("/data-exchange/jobs");
        jobs.Icon.Should().Be("History");
        jobs.Resource.Should().Be("datatransfer.jobs.view");
        jobs.FeatureFlag.Should().Be("DataTransfer.Access");
        jobs.SortOrder.Should().Be(2);
        jobs.RequiresTenantContext.Should().BeTrue();

        var presets = rootGroup.Children[2];
        presets.Slug.Should().Be("data-transfer-presets");
        presets.Route.Should().Be("/data-exchange/presets");
        presets.Icon.Should().Be("SlidersHorizontal");
        presets.Resource.Should().Be("datatransfer.presets.view");
        presets.FeatureFlag.Should().Be("DataTransfer.Access");
        presets.SortOrder.Should().Be(3);
        presets.RequiresTenantContext.Should().BeTrue();
    }

    [Fact]
    public async Task ListJobsAndPresets_WithSearchAndStatusFilters_FilterAccuratelyAndIsolateTenants()
    {
        var dbName = $"dt-filter-test-{Guid.NewGuid():N}";
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var (_, dbA, _) = BuildOrchestrator(dbName, new TenantUserStub(tenantA));
        var (orchA, _, _) = BuildOrchestrator(dbName, new TenantUserStub(tenantA));

        dbA.Jobs.AddRange(
            new DataTransferJob
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                Kind = DataTransferJobKind.Import,
                EntityKey = "crm.lead",
                ImportMode = "Insert",
                OnboardingMode = "StagedPendingInvite",
                FileFormat = "xlsx",
                OriginalFileName = "ahly-spring-leads.xlsx",
                Status = DataTransferJobStatus.Completed,
                TotalRows = 10,
                CommittedRows = 10,
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                Kind = DataTransferJobKind.Import,
                EntityKey = "test.player",
                ImportMode = "Upsert",
                OnboardingMode = "StagedPendingInvite",
                FileFormat = "csv",
                OriginalFileName = "ahly-cancelled-batch.csv",
                Status = DataTransferJobStatus.Cancelled,
                TotalRows = 500,
                ErrorSummary = "Cancelled by admin during Ahly migration",
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                Kind = DataTransferJobKind.Export,
                EntityKey = "venue.court",
                ImportMode = "Export",
                OnboardingMode = "None",
                FileFormat = "xlsx",
                OriginalFileName = "venue-courts-export.xlsx",
                Status = DataTransferJobStatus.Failed,
                ErrorSummary = "Transient timeout",
                RowVersion = Guid.NewGuid().ToByteArray(),
            },
            new DataTransferJob
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                Kind = DataTransferJobKind.Import,
                EntityKey = "crm.lead",
                ImportMode = "Insert",
                OnboardingMode = "StagedPendingInvite",
                FileFormat = "xlsx",
                OriginalFileName = "ahly-other-tenant-secret.xlsx",
                Status = DataTransferJobStatus.Completed,
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );

        dbA.MappingPresets.AddRange(
            new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                EntityKey = "crm.lead",
                Name = "Quarterly Ahly Intake",
                ImportMode = "Upsert",
                MappingJson = "[]",
                IsDefault = true,
            },
            new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                EntityKey = "venue.court",
                Name = "Pitch Layout Standard",
                ImportMode = "Insert",
                MappingJson = "[]",
                IsDefault = false,
            },
            new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                EntityKey = "crm.lead",
                Name = "Quarterly Rival Club Intake",
                ImportMode = "Insert",
                MappingJson = "[]",
                IsDefault = false,
            }
        );

        await dbA.SaveChangesAsync();

        var searchJobs = await orchA.ListJobsAsync(1, 20, entityKey: null, search: "AHLY");
        searchJobs.IsSuccess.Should().BeTrue();
        searchJobs.Value.Items.Should().HaveCount(2);
        searchJobs
            .Value.Items.Should()
            .NotContain(j => j.OriginalFileName != null && j.OriginalFileName.Contains("secret"));

        var statusAndEntityJobs = await orchA.ListJobsAsync(
            1,
            20,
            entityKey: "test-player",
            search: "ahly",
            status: DataTransferJobStatus.Cancelled
        );
        statusAndEntityJobs.IsSuccess.Should().BeTrue();
        statusAndEntityJobs
            .Value.Items.Should()
            .ContainSingle()
            .Which.OriginalFileName.Should()
            .Be("ahly-cancelled-batch.csv");

        var searchPresets = await orchA.ListPresetsAsync(entityKey: null, search: "QUARTERLY");
        searchPresets.IsSuccess.Should().BeTrue();
        searchPresets
            .Value.Should()
            .ContainSingle()
            .Which.Name.Should()
            .Be("Quarterly Ahly Intake");

        // Validator boundaries for Search and Status
        var jobsValidator = new ListDataTransferJobsQueryValidator();
        (
            await jobsValidator.ValidateAsync(
                new ListDataTransferJobsQuery(1, 20, null, "ok", DataTransferJobStatus.Cancelled)
            )
        )
            .IsValid.Should()
            .BeTrue();
        (
            await jobsValidator.ValidateAsync(
                new ListDataTransferJobsQuery(1, 20, null, new string('a', 129))
            )
        )
            .IsValid.Should()
            .BeFalse();
        (
            await jobsValidator.ValidateAsync(
                new ListDataTransferJobsQuery(1, 20, null, null, (DataTransferJobStatus)999)
            )
        )
            .IsValid.Should()
            .BeFalse();

        var presetsValidator = new ListDataExchangePresetsQueryValidator();
        (
            await presetsValidator.ValidateAsync(
                new ListDataExchangePresetsQuery("crm.lead", "valid")
            )
        )
            .IsValid.Should()
            .BeTrue();
        (
            await presetsValidator.ValidateAsync(
                new ListDataExchangePresetsQuery("crm.lead", new string('x', 129))
            )
        )
            .IsValid.Should()
            .BeFalse();
    }

    [Fact]
    public async Task BackgroundWorker_ProcessPendingAndSingleJob_FailsClosedWithoutSnapshotAndProcessesValidTenantJobs()
    {
        var dbName = $"dt-worker-filter-{Guid.NewGuid():N}";
        var sharedBlobs = new InMemoryTestBlobStorage();
        var tenantId = Guid.NewGuid();

        var tenantProvider = new RecordingBatchPlayerProvider();
        var (tenantOrch, tenantDb, quotaCounter) = BuildOrchestrator(
            dbName,
            new TenantUserStub(tenantId),
            sharedBlobs,
            [tenantProvider]
        );

        // 251 rows > SyncRowThreshold (250) queues the job automatically instead of running synchronously
        var rows251 = Enumerable
            .Range(1, 251)
            .Select(i =>
                (IReadOnlyList<string>)[$"P-{i:D3}", $"Player {i}", $"player{i}@club.test"]
            )
            .ToList();
        var rows251Batch2 = Enumerable
            .Range(252, 251)
            .Select(i =>
                (IReadOnlyList<string>)[$"P-{i:D3}", $"Player {i}", $"player{i}@club.test"]
            )
            .ToList();

        Guid missingSnapshotJobId;
        Guid queuedJobId;

        using (var xlsx1 = BuildPlayersWorkbook(rows251))
        {
            var inspect1 = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx1,
                "batch1.xlsx",
                multiSheet: false
            );
            inspect1.IsSuccess.Should().BeTrue();
            var exec1 = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(inspect1.Value.UploadId, "batch1.xlsx")
            );
            exec1.IsSuccess.Should().BeTrue();
            exec1.Value.Status.Should().Be(DataTransferJobStatus.Queued);
            missingSnapshotJobId = exec1.Value.JobId;
        }

        // Clear ActorSnapshotJson on job 1 to verify missing worker snapshots fail closed without fabricating identity
        var dbJob1 = await tenantDb.Jobs.FirstAsync(j => j.Id == missingSnapshotJobId);
        dbJob1.ActorSnapshotJson = null;
        dbJob1.RowVersion = Guid.NewGuid().ToByteArray();
        await tenantDb.SaveChangesAsync();

        using (var xlsx2 = BuildPlayersWorkbook(rows251Batch2))
        {
            var inspect2 = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx2,
                "batch2.xlsx",
                multiSheet: false
            );
            inspect2.IsSuccess.Should().BeTrue();
            var exec2 = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(inspect2.Value.UploadId, "batch2.xlsx")
            );
            exec2.IsSuccess.Should().BeTrue();
            exec2.Value.Status.Should().Be(DataTransferJobStatus.Queued);
            queuedJobId = exec2.Value.JobId;
        }

        // Worker runs unauthenticated with TenantId == null (HttpContext == null)
        var workerProvider = new RecordingBatchPlayerProvider();
        var (workerOrch, _, _) = BuildOrchestrator(
            dbName,
            new UnauthenticatedWorkerUserStub(),
            sharedBlobs,
            [workerProvider],
            quotaCounter
        );

        var singleProcessed = await workerOrch.ProcessSingleJobAsync(missingSnapshotJobId);
        singleProcessed.Should().BeFalse();

        var pendingProcessedCount = await workerOrch.ProcessPendingJobsAsync();
        pendingProcessedCount.Should().Be(1);
        workerProvider.ObservedAmbientTenants.Should().Contain(tenantId);

        tenantDb.ChangeTracker.Clear();
        var reloaded1 = await tenantDb.Jobs.FirstAsync(j => j.Id == missingSnapshotJobId);
        var reloaded2 = await tenantDb.Jobs.FirstAsync(j => j.Id == queuedJobId);

        reloaded1.Status.Should().Be(DataTransferJobStatus.Failed);
        reloaded1.CommittedRows.Should().Be(0);
        reloaded1.ErrorSummary.Should().NotBeNullOrWhiteSpace();
        reloaded2.Status.Should().Be(DataTransferJobStatus.Completed);
        reloaded2.CommittedRows.Should().Be(251);
        workerProvider.TotalCommittedRows.Should().Be(251);
    }

    [Fact]
    public async Task BackgroundWorker_WhenCancelJobConcurrentlyModifiesRunningJob_HandlesDbUpdateConcurrencyExceptionAndPreservesCancelledState()
    {
        var dbName = $"dt-concurrency-cancel-{Guid.NewGuid():N}";
        var sharedBlobs = new InMemoryTestBlobStorage();
        var tenantId = Guid.NewGuid();
        var leaseId = Guid.NewGuid();

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, "Players", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 0,
                    Reserved: 0,
                    MaxLimit: 1000,
                    RemainingSlots: 1000
                )
            );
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
                1000,
                1000,
                null
            ));

        var (tenantOrch, tenantDb, _) = BuildOrchestrator(
            dbName,
            new TenantUserStub(tenantId),
            sharedBlobs,
            [new RecordingBatchPlayerProvider()],
            quotaCounter
        );

        // 300 rows = Chunk 1 (250 rows) + Chunk 2 (50 rows)
        var rows300 = Enumerable
            .Range(1, 300)
            .Select(i => (IReadOnlyList<string>)[$"P-{i:D3}", $"Player {i}", $"p{i}@club.test"])
            .ToList();

        Guid jobId;
        using (var xlsx = BuildPlayersWorkbook(rows300))
        {
            var inspect = await tenantOrch.InspectUploadAsync(
                "test.player",
                xlsx,
                "players-300.xlsx",
                multiSheet: false
            );
            inspect.IsSuccess.Should().BeTrue();
            var exec = await tenantOrch.ExecuteImportAsync(
                CreateExecuteRequest(inspect.Value.UploadId, "players-300.xlsx")
            );
            exec.IsSuccess.Should().BeTrue();
            exec.Value.Status.Should().Be(DataTransferJobStatus.Queued);
            jobId = exec.Value.JobId;
        }

        // Cancel on the SEPARATE tenant context right inside Chunk 1 so worker SaveChanges hits DbUpdateConcurrencyException
        var cancelSucceeded = false;
        var workerProvider = new RecordingBatchPlayerProvider(
            async (_, ct) =>
            {
                var cancelRes = await tenantOrch.CancelJobAsync(jobId, ct);
                cancelRes.IsSuccess.Should().BeTrue();
                cancelRes.Value.Status.Should().Be(DataTransferJobStatus.Cancelled);
                cancelSucceeded = true;
            }
        );

        var (workerOrch, _, _) = BuildOrchestrator(
            dbName,
            new UnauthenticatedWorkerUserStub(),
            sharedBlobs,
            [workerProvider],
            quotaCounter
        );

        var processed = await workerOrch.ProcessSingleJobAsync(jobId);

        cancelSucceeded.Should().BeTrue();
        // Chunk 2 (remaining 50 rows) MUST NOT execute after cancellation
        workerProvider.ExecuteChunkCallCount.Should().Be(1);

        tenantDb.ChangeTracker.Clear();
        var finalJob = await tenantDb.Jobs.FirstAsync(j => j.Id == jobId);
        finalJob.Status.Should().Be(DataTransferJobStatus.Cancelled);
        finalJob.CommittedRows.Should().Be(250);
        finalJob.CreatedRows.Should().Be(250);

        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseId, 250, Arg.Any<CancellationToken>());
        processed.Should().BeFalse();
    }

    [Fact]
    public async Task BackgroundWorker_CleanupExpiredArtifactsAsync_RemovesTenantBlobsWithoutHttpContext()
    {
        var dbName = $"dt-cleanup-{Guid.NewGuid():N}";
        var sharedBlobs = new InMemoryTestBlobStorage();
        var tenantId = Guid.NewGuid();
        var jobId = Guid.NewGuid();

        var (_, tenantDb, _) = BuildOrchestrator(dbName, new TenantUserStub(tenantId), sharedBlobs);

        var srcKey = $"{tenantId}/source/{jobId}.xlsx";
        var rejKey = $"{tenantId}/rejected/{jobId}.xlsx";
        var expKey = $"{tenantId}/export/{jobId}.xlsx";
        await sharedBlobs.UploadAsync("data-transfer", srcKey, new MemoryStream([1, 2, 3]));
        await sharedBlobs.UploadAsync("data-transfer", rejKey, new MemoryStream([4, 5, 6]));
        await sharedBlobs.UploadAsync("data-transfer", expKey, new MemoryStream([7, 8, 9]));

        tenantDb.Jobs.Add(
            new DataTransferJob
            {
                Id = jobId,
                TenantId = tenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "crm.lead",
                ImportMode = "Insert",
                OnboardingMode = "StagedPendingInvite",
                FileFormat = "xlsx",
                OriginalFileName = "expired.xlsx",
                Status = DataTransferJobStatus.Completed,
                SourceBlobKey = srcKey,
                RejectedBlobKey = rejKey,
                ExportBlobKey = expKey,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-10),
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await tenantDb.SaveChangesAsync();

        var (workerOrch, _, _) = BuildOrchestrator(
            dbName,
            new UnauthenticatedWorkerUserStub(),
            sharedBlobs
        );

        var cleaned = await workerOrch.CleanupExpiredArtifactsAsync();

        cleaned.Should().Be(1);
        (await sharedBlobs.ExistsAsync("data-transfer", $"{tenantId}/source/{jobId}.xlsx"))
            .Should()
            .BeFalse();
        (await sharedBlobs.ExistsAsync("data-transfer", $"{tenantId}/rejected/{jobId}.xlsx"))
            .Should()
            .BeFalse();
        (await sharedBlobs.ExistsAsync("data-transfer", $"{tenantId}/export/{jobId}.xlsx"))
            .Should()
            .BeFalse();

        tenantDb.ChangeTracker.Clear();
        var cleanedJob = await tenantDb.Jobs.FirstAsync(j => j.Id == jobId);
        cleanedJob.SourceBlobKey.Should().BeNull();
        cleanedJob.RejectedBlobKey.Should().BeNull();
        cleanedJob.ExportBlobKey.Should().BeNull();
    }

    private static DataExchangeExecuteImportRequestDto CreateExecuteRequest(
        Guid uploadId,
        string fileName
    ) =>
        new(
            uploadId,
            "xlsx",
            fileName,
            "test.player",
            IsMultiSheet: false,
            DataExchangeImportMode.Insert,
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

    private static MemoryStream BuildPlayersWorkbook(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Data");
            ws.Cell(1, 1).Value = "ExternalKey";
            ws.Cell(1, 2).Value = "FullName";
            ws.Cell(1, 3).Value = "Email";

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

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        IQuotaCounterService QuotaCounter
    ) BuildOrchestrator(
        string dbName,
        ICurrentUser currentUser,
        InMemoryTestBlobStorage? blobStorage = null,
        IEnumerable<IEntityDataExchangeProvider>? providers = null,
        IQuotaCounterService? quotaCounter = null
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        var db = new PostgreSqlDataTransferDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var effectiveQuota = quotaCounter ?? CreateUnlimitedQuotaMock();

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var adminInfoResolver = Substitute.For<IAdminInfoResolver>();
        adminInfoResolver
            .IsActiveAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var adminPermissionCache = Substitute.For<IAdminPermissionCache>();
        adminPermissionCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    currentUser.Permissions.Concat([
                        "datatransfer.jobs.view",
                        "datatransfer.jobs.manage",
                        "test.import",
                        "test.export",
                        "test.create",
                        "test.update",
                        "test.view",
                    ]),
                    StringComparer.OrdinalIgnoreCase
                )
            );
        adminPermissionCache
            .GetIsSystemProtectedAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(currentUser.IsSystemProtectedAdmin);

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
            providers ?? [new RecordingBatchPlayerProvider()],
            new SpreadsheetStreamEngine(),
            blobStorage ?? new InMemoryTestBlobStorage(),
            currentUser,
            featureChecker,
            effectiveQuota,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            adminInfoResolver: adminInfoResolver,
            adminPermissionCache: adminPermissionCache,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache
        );

        return (orchestrator, db, effectiveQuota);
    }

    private static IQuotaCounterService CreateUnlimitedQuotaMock()
    {
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
        quotaCounter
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
        return quotaCounter;
    }

    private sealed class RecordingBatchPlayerProvider(
        Func<int, CancellationToken, Task>? onChunkAsync = null
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.player";
        public int ExecuteChunkCallCount { get; private set; }
        public int TotalCommittedRows { get; private set; }
        public List<Guid?> ObservedAmbientTenants { get; } = [];

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: EntityKey,
                    OwningModule: "Test",
                    DisplayNameEn: "Players",
                    DisplayNameAr: "اللاعبون",
                    DescriptionEn: "Players",
                    DescriptionAr: "اللاعبون",
                    RequiredFeatureKey: string.Empty,
                    ModuleImportFeatureKey: string.Empty,
                    RequiredImportPermission: "test.import",
                    RequiredExportPermission: "test.export",
                    RequiredCreatePermission: "test.create",
                    RequiredUpdatePermission: "test.update",
                    RequiredViewPermission: "test.view",
                    QuotaResourceType: "Players",
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes:
                    [
                        DataExchangeImportMode.Insert,
                        DataExchangeImportMode.Update,
                        DataExchangeImportMode.Upsert,
                    ],
                    ParentEntityKeys: [],
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "ExternalKey",
                            "External Key",
                            "المفتاح الخارجي",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                        new DataExchangeColumnDescriptor(
                            "FullName",
                            "Full Name",
                            "الاسم الكامل",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                        new DataExchangeColumnDescriptor(
                            "Email",
                            "Email",
                            "البريد الإلكتروني",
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

        public async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        )
        {
            ExecuteChunkCallCount++;
            var snapshot = DataExchangeAmbientContext.Current;
            ObservedAmbientTenants.Add(snapshot?.ContextTenantId ?? snapshot?.ClaimTenantId);

            if (onChunkAsync is not null)
                await onChunkAsync(ExecuteChunkCallCount, context.CancellationToken);

            var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
            foreach (var r in rows)
            {
                TotalCommittedRows++;
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        r.RowNumber,
                        true,
                        Guid.NewGuid(),
                        true,
                        r.ExternalKey,
                        null,
                        null,
                        null
                    )
                );
            }

            return new DataExchangeChunkResult(outcomes, rows.Count);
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

    private sealed class TenantUserStub(Guid tenantId) : ICurrentUser
    {
        private static readonly HashSet<string> AllPerms = new(StringComparer.OrdinalIgnoreCase)
        {
            "test.import",
            "test.export",
            "test.create",
            "test.update",
            "test.view",
            "datatransfer.jobs.view",
            "datatransfer.jobs.manage",
            "datatransfer.presets.view",
            "datatransfer.presets.manage",
        };

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "tenant-admin";
        public bool IsAuthenticated => true;
        public bool IsAdmin => true;
        public bool IsSuperAdmin => false;
        public bool IsSystemProtectedAdmin => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["Admin"];
        public IEnumerable<string> Permissions => AllPerms;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) => AllPerms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            AllPerms.Contains(permission) && targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class UnauthenticatedWorkerUserStub : ICurrentUser
    {
        public Guid? Id => null;
        public string? Username => null;
        public bool IsAuthenticated => false;
        public bool IsAdmin => false;
        public bool IsSuperAdmin => false;
        public bool IsSystemProtectedAdmin => false;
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

    private sealed class InMemoryTestBlobStorage : IBlobStorage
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
}
