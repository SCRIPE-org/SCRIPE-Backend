using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeOrchestratorExecutionTests
{
    [Fact]
    public async Task DryRunAndExecuteImport_WhenNewInsertsExceedQuota_BlocksBeforeAnyRowCommits()
    {
        var tenantId = Guid.NewGuid();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, "Players", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 8,
                    Reserved: 0,
                    MaxLimit: 10,
                    RemainingSlots: 2
                )
            );

        var playerProvider = new RecordingPlayerProvider();
        var (orchestrator, _, _) = BuildHarness(tenantId, quotaCounter, [playerProvider]);

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["P-1", "Player One", "p1@club.test"],
                ["P-2", "Player Two", "p2@club.test"],
                ["P-3", "Player Three", "p3@club.test"],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "players.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        DataExchangeColumnMapping[] mappings =
        [
            new("ExternalKey", "ExternalKey"),
            new("FullName", "FullName"),
            new("Email", "Email"),
        ];

        var dryRun = await orchestrator.DryRunAsync(
            new DataExchangeDryRunRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        dryRun.IsSuccess.Should().BeTrue();
        dryRun.Value.QuotaPassed.Should().BeFalse();
        dryRun.Value.CanExecute.Should().BeFalse();
        dryRun.Value.EstimatedNewInserts.Should().Be(3);
        dryRun.Value.QuotaDenialReason.Should().Contain("only 2 of 10");

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "players.xlsx",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        execute.IsFailure.Should().BeTrue();
        execute.Error.Code.Should().Be("DataTransfer.QuotaExceeded");
        playerProvider.ExecuteChunkCallCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteImport_WhenTryReserveSlotsDeniesLease_BlocksBeforeAnyRowCommits()
    {
        var tenantId = Guid.NewGuid();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, "Players", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 5,
                    Reserved: 0,
                    MaxLimit: 10,
                    RemainingSlots: 5
                )
            );
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                "Players",
                2,
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new QuotaReservationLeaseResult(
                    false,
                    null,
                    0,
                    0,
                    10,
                    "Concurrent reservation exhausted remaining quota."
                )
            );

        var playerProvider = new RecordingPlayerProvider();
        var (orchestrator, _, _) = BuildHarness(tenantId, quotaCounter, [playerProvider]);

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["P-1", "Player One", "p1@club.test"],
                ["P-2", "Player Two", "p2@club.test"],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "players.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        DataExchangeColumnMapping[] mappings =
        [
            new("ExternalKey", "ExternalKey"),
            new("FullName", "FullName"),
            new("Email", "Email"),
        ];

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "players.xlsx",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        execute.IsFailure.Should().BeTrue();
        execute.Error.Code.Should().Be("DataTransfer.QuotaExceeded");
        playerProvider.ExecuteChunkCallCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteImport_PartialCommit_GeneratesRejectedXlsxWithDiagnosticHeadersAndRoundTripsCleanly()
    {
        var tenantId = Guid.NewGuid();
        var quotaCounter = CreateUnlimitedQuotaMock(tenantId);
        var playerProvider = new RecordingPlayerProvider(failExternalKeys: ["P-FAIL-COMMIT"]);
        var (orchestrator, _, _) = BuildHarness(tenantId, quotaCounter, [playerProvider]);

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["ExternalKey", "FullName", "Email"],
            [
                ["P-OK-1", "Youssef Aly", "youssef@club.test"],
                ["P-BAD-EMAIL", "Karim Adel", "not-an-email"],
                ["P-FAIL-COMMIT", "Tarek Mostafa", "tarek@club.test"],
                ["P-OK-2", "Hossam Hassan", "hossam@club.test"],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            xlsx,
            "players.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        DataExchangeColumnMapping[] mappings =
        [
            new("ExternalKey", "ExternalKey"),
            new("FullName", "FullName"),
            new("Email", "Email"),
        ];

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "players.xlsx",
                "test.player",
                IsMultiSheet: false,
                DataExchangeImportMode.Upsert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        execute.IsSuccess.Should().BeTrue();
        execute.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        execute.Value.TotalRows.Should().Be(4);
        execute.Value.CommittedRows.Should().Be(2);
        execute.Value.CreatedRows.Should().Be(2);
        execute.Value.RejectedRows.Should().Be(2);
        execute.Value.HasRejectedWorkbook.Should().BeTrue();
        playerProvider.CommittedExternalKeys.Should().BeEquivalentTo(["P-OK-1", "P-OK-2"]);

        // Download rejected workbook and verify diagnostic headers and rows
        var download = await orchestrator.DownloadArtifactAsync(execute.Value.JobId, "rejected");
        download.IsSuccess.Should().BeTrue();

        using var rejBuffer = new MemoryStream();
        await download.Value.Content.CopyToAsync(rejBuffer);
        rejBuffer.Position = 0;

        using (var wb = new XLWorkbook(rejBuffer))
        {
            var ws = wb.Worksheet(1);
            var headers = Enumerable.Range(1, 8).Select(c => ws.Cell(1, c).GetString()).ToList();
            headers
                .Should()
                .Contain([
                    "_RowNumber",
                    "_ErrorCode",
                    "_ErrorColumn",
                    "_ErrorMessage",
                    "_CascadeParentRef",
                ]);

            var errorCodes = new[] { ws.Cell(2, 5).GetString(), ws.Cell(3, 5).GetString() };
            errorCodes.Should().Contain("INVALID_EMAIL");
            errorCodes.Should().Contain("COMMIT_FAILED");
        }

        // Re-upload the rejected workbook into InspectUploadAsync and verify all 5 '_' columns are flagged diagnostic
        rejBuffer.Position = 0;
        var reinspect = await orchestrator.InspectUploadAsync(
            "test.player",
            rejBuffer,
            download.Value.FileName,
            multiSheet: false
        );

        reinspect.IsSuccess.Should().BeTrue();
        var sheet = reinspect.Value.Sheets.Should().ContainSingle().Subject;
        string[] diagnosticNames =
        [
            "_RowNumber",
            "_ErrorCode",
            "_ErrorColumn",
            "_ErrorMessage",
            "_CascadeParentRef",
        ];

        foreach (var diag in diagnosticNames)
        {
            var suggestion = sheet.SuggestedMappings.FirstOrDefault(m =>
                m.SourceColumnHeader == diag
            );
            suggestion.Should().NotBeNull();
            suggestion!.IsDiagnosticColumn.Should().BeTrue();
            suggestion.TargetFieldKey.Should().BeNull();
        }
    }

    [Fact]
    public async Task ExecuteImport_MultiSheetTopologicalDag_ExecutesParentFirstCascadesFailuresAndReconcilesLease()
    {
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
                    MaxLimit: 100,
                    RemainingSlots: 100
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
                100,
                100,
                null
            ));

        var executionLog = new List<string>();
        var deptProvider = new RecordingDepartmentProvider(
            executionLog,
            failExternalKeys: ["DEPT-BAD"]
        );
        var playerProvider = new RecordingPlayerProvider(executionLog: executionLog);

        var (orchestrator, _, _) = BuildHarness(
            tenantId,
            quotaCounter,
            [playerProvider, deptProvider]
        );

        // Build multi-sheet workbook with Child sheet FIRST and Parent sheet SECOND to prove DAG sorting
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var playersWs = wb.Worksheets.Add("Players");
            playersWs.Cell(1, 1).Value = "ExternalKey";
            playersWs.Cell(1, 2).Value = "FullName";
            playersWs.Cell(1, 3).Value = "Email";
            playersWs.Cell(1, 4).Value = "DepartmentRef";
            playersWs.Cell(2, 1).Value = "P-GOOD";
            playersWs.Cell(2, 2).Value = "Valid Child";
            playersWs.Cell(2, 3).Value = "child1@club.test";
            playersWs.Cell(2, 4).Value = "DEPT-1";
            playersWs.Cell(3, 1).Value = "P-ORPHAN";
            playersWs.Cell(3, 2).Value = "Orphan Child";
            playersWs.Cell(3, 3).Value = "child2@club.test";
            playersWs.Cell(3, 4).Value = "DEPT-BAD";

            var deptWs = wb.Worksheets.Add("Departments");
            deptWs.Cell(1, 1).Value = "ExternalKey";
            deptWs.Cell(1, 2).Value = "Name";
            deptWs.Cell(2, 1).Value = "DEPT-1";
            deptWs.Cell(2, 2).Value = "First Team";
            deptWs.Cell(3, 1).Value = "DEPT-BAD";
            deptWs.Cell(3, 2).Value = "Invalid Team";

            wb.SaveAs(ms);
        }
        ms.Position = 0;

        var inspect = await orchestrator.InspectUploadAsync(
            "test.player",
            ms,
            "migration.xlsx",
            multiSheet: true
        );
        inspect.IsSuccess.Should().BeTrue();

        // Intentionally submit Child sheet mapping BEFORE Parent sheet mapping
        DataExchangeSheetMappingInputDto[] sheetMappings =
        [
            new(
                "Players",
                "test.player",
                DataExchangeImportMode.Insert,
                [
                    new("ExternalKey", "ExternalKey"),
                    new("FullName", "FullName"),
                    new("Email", "Email"),
                    new("DepartmentRef", "DepartmentRef"),
                ]
            ),
            new(
                "Departments",
                "test.department",
                DataExchangeImportMode.Insert,
                [new("ExternalKey", "ExternalKey"), new("Name", "Name")]
            ),
        ];

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                "migration.xlsx",
                "test.player",
                IsMultiSheet: true,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: sheetMappings
            )
        );

        execute.IsSuccess.Should().BeTrue();
        execute.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        execute.Value.CommittedRows.Should().Be(2); // 1 parent + 1 child
        execute.Value.CreatedRows.Should().Be(2);
        execute.Value.RejectedRows.Should().Be(2); // 1 failed parent + 1 cascade-deferred child
        execute.Value.CascadeDeferredRows.Should().Be(1);
        execute.Value.HasRejectedWorkbook.Should().BeTrue();

        // Topological DAG order: Department executes strictly before Player
        executionLog.Should().Equal("test.department", "test.player");

        // Valid child received resolved parent GUID from sessionResolvedKeys
        var committedChild = playerProvider.CommittedPayloads.Should().ContainSingle().Subject;
        committedChild.ExternalKey.Should().Be("P-GOOD");
        committedChild
            .ResolvedLookups["DepartmentRef"]
            .Should()
            .Be(deptProvider.CreatedIdsByKey["DEPT-1"]);

        // Rejected workbook contains child row with PARENT_ROW_FAILED and _CascadeParentRef
        var download = await orchestrator.DownloadArtifactAsync(execute.Value.JobId, "rejected");
        download.IsSuccess.Should().BeTrue();
        using var rejMs = new MemoryStream();
        await download.Value.Content.CopyToAsync(rejMs);
        rejMs.Position = 0;

        using (var rejWb = new XLWorkbook(rejMs))
        {
            var playersRej = rejWb.Worksheet("Players");
            playersRej.Cell(2, 6).GetString().Should().Be("PARENT_ROW_FAILED");
            playersRej.Cell(2, 9).GetString().Should().Be("test.department:DEPT-BAD");
        }

        // Quota reservation lease reserved ONLY the 2 estimated Player inserts (not Department rows)
        // and reconciled with the 1 confirmed Player insert (not Department rows).
        await quotaCounter
            .Received(1)
            .TryReserveSlotsAsync(
                tenantId,
                "Players",
                2,
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseId, 1, Arg.Any<CancellationToken>());
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        InMemoryTestBlobStorage BlobStorage
    ) BuildHarness(
        Guid tenantId,
        IQuotaCounterService quotaCounter,
        IEnumerable<IEntityDataExchangeProvider> providers
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var currentUser = new TestCurrentUser(tenantId);
        var db = new PostgreSqlDataTransferDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var lookupRegistry = Substitute.For<IEntityLookupRegistry>();
        var auditService = Substitute.For<IAuditService>();
        var blobStorage = new InMemoryTestBlobStorage();

        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobStorage,
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            lookupRegistry,
            auditService,
            NullLogger<DataExchangeOrchestrator>.Instance
        );

        return (orchestrator, db, blobStorage);
    }

    private static IQuotaCounterService CreateUnlimitedQuotaMock(Guid tenantId)
    {
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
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

    private sealed class RecordingDepartmentProvider(
        List<string> executionLog,
        IEnumerable<string>? failExternalKeys = null
    ) : IEntityDataExchangeProvider
    {
        private readonly HashSet<string> _failKeys = failExternalKeys?.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        ) ?? [];

        public string EntityKey => "test.department";
        public Dictionary<string, Guid> CreatedIdsByKey { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: EntityKey,
                    OwningModule: "Test",
                    DisplayNameEn: "Departments",
                    DisplayNameAr: "الأقسام",
                    DescriptionEn: "Departments",
                    DescriptionAr: "الأقسام",
                    RequiredFeatureKey: string.Empty,
                    ModuleImportFeatureKey: string.Empty,
                    RequiredImportPermission: "test.import",
                    RequiredExportPermission: "test.export",
                    RequiredCreatePermission: "test.create",
                    RequiredUpdatePermission: "test.update",
                    RequiredViewPermission: "test.view",
                    QuotaResourceType: null,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes: [DataExchangeImportMode.Insert, DataExchangeImportMode.Upsert],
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
                            "Name",
                            "Name",
                            "الاسم",
                            DataExchangeColumnType.String,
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
            executionLog.Add(EntityKey);
            var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
            var created = 0;

            foreach (var r in rows)
            {
                if (r.ExternalKey is not null && _failKeys.Contains(r.ExternalKey))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            r.RowNumber,
                            false,
                            null,
                            false,
                            r.ExternalKey,
                            "DEPT_REJECTED",
                            "ExternalKey",
                            "Department rejected in chunk."
                        )
                    );
                }
                else
                {
                    var id = Guid.NewGuid();
                    if (r.ExternalKey is not null)
                        CreatedIdsByKey[r.ExternalKey] = id;
                    created++;
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            r.RowNumber,
                            true,
                            id,
                            true,
                            r.ExternalKey,
                            null,
                            null,
                            null
                        )
                    );
                }
            }

            return ValueTask.FromResult(new DataExchangeChunkResult(outcomes, created));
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

    private sealed class RecordingPlayerProvider(
        IEnumerable<string>? failExternalKeys = null,
        List<string>? executionLog = null
    ) : IEntityDataExchangeProvider
    {
        private readonly HashSet<string> _failKeys = failExternalKeys?.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        ) ?? [];

        public string EntityKey => "test.player";
        public int ExecuteChunkCallCount { get; private set; }
        public List<string> CommittedExternalKeys { get; } = [];
        public List<DataExchangeRowPayload> CommittedPayloads { get; } = [];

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
                    ParentEntityKeys: ["test.department"],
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
                        new DataExchangeColumnDescriptor(
                            "DepartmentRef",
                            "Department",
                            "القسم",
                            DataExchangeColumnType.Lookup,
                            LookupEntityKey: "test.department"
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
            ExecuteChunkCallCount++;
            executionLog?.Add(EntityKey);

            var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
            var created = 0;

            foreach (var r in rows)
            {
                if (r.ExternalKey is not null && _failKeys.Contains(r.ExternalKey))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            r.RowNumber,
                            false,
                            null,
                            false,
                            r.ExternalKey,
                            "COMMIT_FAILED",
                            "ExternalKey",
                            "Simulated commit failure."
                        )
                    );
                }
                else
                {
                    var id = Guid.NewGuid();
                    created++;
                    if (r.ExternalKey is not null)
                        CommittedExternalKeys.Add(r.ExternalKey);
                    CommittedPayloads.Add(r);
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            r.RowNumber,
                            true,
                            id,
                            true,
                            r.ExternalKey,
                            null,
                            null,
                            null
                        )
                    );
                }
            }

            return ValueTask.FromResult(new DataExchangeChunkResult(outcomes, created));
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

    private sealed class TestCurrentUser(Guid tenantId) : ICurrentUser
    {
        private static readonly HashSet<string> AllTestPerms = new(StringComparer.OrdinalIgnoreCase)
        {
            "test.import",
            "test.export",
            "test.create",
            "test.update",
            "test.view",
            "datatransfer.jobs.view",
            "datatransfer.migrations.execute",
        };

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "tester";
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
        public IEnumerable<string> Permissions => AllTestPerms;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) => AllTestPerms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            AllTestPerms.Contains(permission) && targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("User", StringComparison.OrdinalIgnoreCase);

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
