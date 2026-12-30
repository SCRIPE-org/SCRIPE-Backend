using System.Collections.Concurrent;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using API.Health;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using DataTransfer.Application.Validators;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Regression tests covering resilient Development blob fallback, OWASP/stream error mapping (422 vs 503),
/// multi-sheet inspect permission/feature filtering, background actor FLS/confidential artifact download guards,
/// unmapped restricted/hard-denied raw-cell redaction, preset/template/Pass-2 self-FK authorization,
/// polymorphic comma-separated LookupEntityKey + composite natural keys, idempotency contracts, validators,
/// entity optimistic concurrency tokens, and Oracle migration filter safety.
/// </summary>
public sealed class DataTransferCoreHardeningTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ResilientDevelopmentBlobStorage_WhenCloudProviderFails_LatchesToLocalStorageRewindsStreamAndReportsDegradedHealth()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"scripe-blob-fallback-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["BlobStorage:Provider"] = "AzureBlob",
                        ["BlobStorage:ConnectionString"] = "", // Missing dev cloud creds triggers fallback
                        ["BlobStorage:BasePath"] = "FileHost",
                        ["BlobStorage:ContainerPrefix"] = "",
                    }
                )
                .Build();

            var loggerProvider = new CapturingLoggerProvider();
            var webEnv = Substitute.For<IWebHostEnvironment>();
            webEnv.EnvironmentName.Returns(Environments.Development);
            webEnv.ContentRootPath.Returns(tempDir);

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(config);
            services.AddSingleton<IHostEnvironment>(webEnv);
            services.AddSingleton<IWebHostEnvironment>(webEnv);
            services.AddLogging(b => b.AddProvider(loggerProvider));
            services.AddBlobStorage(config);

            await using var sp = services.BuildServiceProvider();
            var storage = sp.GetRequiredService<IBlobStorage>();
            storage.Should().BeAssignableTo<IBlobStorageFallbackStatus>();
            var fallbackStatus = (IBlobStorageFallbackStatus)storage;
            fallbackStatus.IsUsingLocalFallback.Should().BeFalse();

            var payloadBytes = Encoding.UTF8.GetBytes("id,name\n1,Zamalek Sporting Club\n");
            using var uploadStream = new NonZeroStartSeekableStream(payloadBytes, initialOffset: 0);

            var key = $"staging/{Guid.NewGuid():N}/{Guid.NewGuid():N}.csv";
            var uploadedUrl = await storage.UploadAsync(
                "data-transfer",
                key,
                uploadStream,
                "text/csv"
            );

            fallbackStatus.IsUsingLocalFallback.Should().BeTrue();
            fallbackStatus.ConfiguredProvider.Should().Be("AzureBlob");
            uploadedUrl.Should().Contain(key);

            // Second operation uses latched local storage without re-logging warning
            (await storage.ExistsAsync("data-transfer", key))
                .Should()
                .BeTrue();
            await using (var downloaded = await storage.DownloadAsync("data-transfer", key))
            {
                downloaded.Should().NotBeNull();
                using var reader = new StreamReader(downloaded!, Encoding.UTF8);
                (await reader.ReadToEndAsync()).Should().Be("id,name\n1,Zamalek Sporting Club\n");
            }

            loggerProvider
                .Messages.Count(m => m.Contains("[DEV BLOB FALLBACK]", StringComparison.Ordinal))
                .Should()
                .Be(1);

            var healthCheck = new StorageHealthCheck(config, webEnv, storage);
            var healthResult = await healthCheck.CheckHealthAsync(new HealthCheckContext());
            healthResult.Status.Should().Be(HealthStatus.Degraded);

            (await storage.DeleteAsync("data-transfer", key)).Should().BeTrue();
            (await storage.ExistsAsync("data-transfer", key)).Should().BeFalse();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task InspectUploadAsync_MultiSheet_SkipsUnauthorizedEntitiesAndMapsParse422AndStorage503()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "datatransfer.migrations.execute",
                "allowed.import",
                "allowed.view",
            ]
        );
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var allowedProvider = new StubEntityProvider(
            entityKey: "test.allowed",
            displayNameEn: "Allowed Contacts",
            requiredFeatureKey: "Allowed.Enabled",
            moduleImportFeatureKey: "Allowed.Import",
            requiredImportPerm: "allowed.import",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Email",
                    "Email",
                    "البريد",
                    DataExchangeColumnType.Email,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
                new DataExchangeColumnDescriptor(
                    "FullName",
                    "Full Name",
                    "الاسم",
                    DataExchangeColumnType.String,
                    IsRequired: true
                ),
            ]
        );
        var deniedPermProvider = new StubEntityProvider(
            entityKey: "test.secret",
            displayNameEn: "Secret Records",
            requiredFeatureKey: "Secret.Enabled",
            moduleImportFeatureKey: "Secret.Import",
            requiredImportPerm: "secret.import",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "SecretCode",
                    "Secret Code",
                    "الرمز",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ]
        );
        var disabledFeatureProvider = new StubEntityProvider(
            entityKey: "test.disabled",
            displayNameEn: "Disabled Tier Entity",
            requiredFeatureKey: "Disabled.Enabled",
            moduleImportFeatureKey: "Disabled.Import",
            requiredImportPerm: "allowed.import",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "TierCode",
                    "Tier Code",
                    "الفئة",
                    DataExchangeColumnType.String,
                    IsRequired: true
                ),
            ]
        );

        var blobStorage = new FaultInjectableBlobStorage();
        var (orchestrator, featureChecker, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [allowedProvider, deniedPermProvider, disabledFeatureProvider],
            blobStorage: blobStorage
        );
        featureChecker
            .IsEnabledAsync(tenantId, "Disabled.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        using var wbStream = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var s1 = wb.Worksheets.Add("Allowed Contacts");
            s1.Cell(1, 1).Value = "Email";
            s1.Cell(1, 2).Value = "Full Name";
            s1.Cell(2, 1).Value = "ali@club.eg";
            s1.Cell(2, 2).Value = "Ali Hassan";

            var s2 = wb.Worksheets.Add("Secret Records");
            s2.Cell(1, 1).Value = "Secret Code";
            s2.Cell(2, 1).Value = "TOP-SECRET-1";

            var s3 = wb.Worksheets.Add("Disabled Tier Entity");
            s3.Cell(1, 1).Value = "Tier Code";
            s3.Cell(2, 1).Value = "TIER-9";

            wb.SaveAs(wbStream);
        }
        wbStream.Position = 0;

        var inspectResult = await orchestrator.InspectUploadAsync(
            "test.allowed",
            wbStream,
            "migration.xlsx",
            multiSheet: true
        );

        inspectResult.IsSuccess.Should().BeTrue();
        inspectResult.Value.Sheets.Should().HaveCount(3);
        inspectResult
            .Value.Sheets.Single(s => s.SheetName == "Allowed Contacts")
            .SuggestedEntityKey.Should()
            .Be("test.allowed");
        inspectResult
            .Value.Sheets.Single(s => s.SheetName == "Secret Records")
            .SuggestedEntityKey.Should()
            .NotBe("test.secret");
        inspectResult
            .Value.Sheets.Single(s => s.SheetName == "Disabled Tier Entity")
            .SuggestedEntityKey.Should()
            .NotBe("test.disabled");

        // Legacy OLE2 .xls magic bytes -> 422 Validation (DataTransfer.InvalidFile), never 500
        using var xlsMagic = new MemoryStream([
            0xD0,
            0xCF,
            0x11,
            0xE0,
            0xA1,
            0xB1,
            0x1A,
            0xE1,
            0x00,
            0x01,
        ]);
        var xlsInspect = await orchestrator.InspectUploadAsync(
            "test.allowed",
            xlsMagic,
            "spoofed.xlsx",
            multiSheet: false
        );
        xlsInspect.IsFailure.Should().BeTrue();
        xlsInspect.Error.Type.Should().Be(ErrorType.Validation);
        xlsInspect.Error.Code.Should().Be("DataTransfer.InvalidFile");
        xlsInspect.Error.Message.Should().Contain("Legacy .xls binary format is not supported");

        // Real storage transport failure -> 503 ServiceUnavailable
        blobStorage.ThrowOnUpload = new HttpRequestException("R2 endpoint unreachable");
        wbStream.Position = 0;
        var storageOutage = await orchestrator.InspectUploadAsync(
            "test.allowed",
            wbStream,
            "valid.xlsx",
            multiSheet: false
        );
        storageOutage.IsFailure.Should().BeTrue();
        storageOutage.Error.Type.Should().Be(ErrorType.ServiceUnavailable);
        storageOutage.Error.Code.Should().Be("DataTransfer.StorageUnavailable");
    }

    [Fact]
    public async Task ExecuteImportAsync_RejectsBackgroundOneTimePassword_AndMarksFailedSyncJobNeverRunning()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(tenantId, allPermissions: true);
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var identityLikeProvider = new StubEntityProvider(
            entityKey: "identity.customer-account",
            displayNameEn: "Users",
            requiredFeatureKey: "Identity.Enabled",
            moduleImportFeatureKey: "Identity.Import",
            requiredImportPerm: "customer-accounts.import",
            supportsOnboarding: true,
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Email",
                    "Email",
                    "البريد",
                    DataExchangeColumnType.Email,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ]
        );

        var blobStorage = new FaultInjectableBlobStorage();
        var (orchestrator, _, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [identityLikeProvider],
            blobStorage: blobStorage
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("Email\nplayer1@club.eg\n"));
        var staged = await orchestrator.InspectUploadAsync(
            "identity.customer-account",
            csv,
            "users.csv",
            multiSheet: false
        );
        staged.IsSuccess.Should().BeTrue();

        // 1. RunInBackground + OneTimeAutoPassword must be rejected with 422
        var bgOtpResult = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: staged.Value.UploadId,
                Format: "csv",
                OriginalFileName: "users.csv",
                EntityKey: "identity.customer-account",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.OneTimeAutoPassword,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: [new DataExchangeColumnMapping("Email", "Email")],
                SheetMappings: null,
                RunInBackground: true
            )
        );
        bgOtpResult.IsFailure.Should().BeTrue();
        bgOtpResult.Error.Type.Should().Be(ErrorType.Validation);

        // 2a. Corrupt staged stream during DryRunAsync -> returns 422 DataTransfer.InvalidFile cleanly
        blobStorage.ResetStagingDownloadCount(corruptStartingFromAttempt: 1);
        var corruptDryRun = await orchestrator.DryRunAsync(
            new DataExchangeDryRunRequestDto(
                UploadId: staged.Value.UploadId,
                Format: "csv",
                EntityKey: "identity.customer-account",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: [new DataExchangeColumnMapping("Email", "Email")],
                SheetMappings: null
            )
        );
        corruptDryRun.IsFailure.Should().BeTrue();
        corruptDryRun.Error.Type.Should().Be(ErrorType.Validation);
        corruptDryRun.Error.Code.Should().Be("DataTransfer.InvalidFile");

        // 2b. DryRun succeeds on download #1, then ExecuteJobCoreAsync hits corrupt stream on download #2 -> returns 422 & job row is Failed (never stuck Running)
        blobStorage.ResetStagingDownloadCount(corruptStartingFromAttempt: 2);
        var corruptSyncResult = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: staged.Value.UploadId,
                Format: "csv",
                OriginalFileName: "users.csv",
                EntityKey: "identity.customer-account",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: [new DataExchangeColumnMapping("Email", "Email")],
                SheetMappings: null,
                RunInBackground: false
            )
        );

        corruptSyncResult.IsFailure.Should().BeTrue();
        corruptSyncResult.Error.Type.Should().Be(ErrorType.Validation);
        corruptSyncResult.Error.Code.Should().Be("DataTransfer.InvalidFile");

        var persistedJobs = await dtDb.Jobs.AsNoTracking().ToListAsync();
        persistedJobs.Should().NotBeEmpty();
        persistedJobs.Should().OnlyContain(j => j.Status == DataTransferJobStatus.Failed);
    }

    [Fact]
    public async Task DownloadArtifactAsync_EnforcesDownloaderFieldLevelAndSensitiveCustomFieldClearance()
    {
        var tenantId = Guid.NewGuid();
        var highPrivCreator = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "lead.export",
                "lead.view",
                "custom-fields.view-sensitive",
            ]
        );
        await using var dtDb = CreateDataTransferDb(tenantId, highPrivCreator);

        var provider = new StubEntityProvider(
            entityKey: "crm.lead",
            displayNameEn: "Leads",
            requiredFeatureKey: "CRM.Enabled",
            moduleImportFeatureKey: "CRM.DataImport",
            requiredImportPerm: "lead.import",
            requiredExportPerm: "lead.export",
            requiredViewPerm: "lead.view",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Email",
                    "Email",
                    "البريد",
                    DataExchangeColumnType.Email
                ),
                new DataExchangeColumnDescriptor(
                    "Salary",
                    "Salary",
                    "الراتب",
                    DataExchangeColumnType.Decimal
                ),
            ]
        );

        var blobStorage = new FaultInjectableBlobStorage();
        var exportBlobKey = $"exports/{tenantId:N}/privileged-export.xlsx";
        await blobStorage.UploadAsync(
            "data-transfer",
            exportBlobKey,
            new MemoryStream([1, 2, 3, 4]),
            "application/octet-stream"
        );

        var creatorSnapshot = DataExchangeAmbientContext.Capture(highPrivCreator)!;
        var exportReq = new DataExchangeExportRequestDto(
            "crm.lead",
            "xlsx",
            "en",
            SelectedColumns: ["Email", "Salary", "cf:ssn"]
        );
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "crm.lead",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ActorSnapshotJson = JsonSerializer.Serialize(creatorSnapshot, WebJson),
            MappingJson = JsonSerializer.Serialize(exportReq, WebJson),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(12),
        };
        dtDb.Jobs.Add(job);
        await dtDb.SaveChangesAsync();

        // Downloader 1: lacks custom-fields.view-sensitive while creator had it
        var noSensitivePermUser = new ScopedTestCurrentUser(
            tenantId,
            permissions: ["datatransfer.jobs.view", "lead.export", "lead.view"]
        );
        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var (orchNoSensitive, _, _) = CreateOrchestrator(
            tenantId,
            noSensitivePermUser,
            dtDb,
            [provider],
            blobStorage: blobStorage,
            flsResolver: flsResolver
        );
        var deniedSensitive = await orchNoSensitive.DownloadArtifactAsync(job.Id, "export");
        deniedSensitive.IsFailure.Should().BeTrue();
        deniedSensitive.Error.Type.Should().Be(ErrorType.Forbidden);

        // Downloader 2: has custom-fields.view-sensitive, but FLS restricts "Salary"
        var flsRestrictedUser = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "lead.export",
                "lead.view",
                "custom-fields.view-sensitive",
            ]
        );
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(["Salary"], StringComparer.OrdinalIgnoreCase))
            );

        var (orchFlsRestricted, _, _) = CreateOrchestrator(
            tenantId,
            flsRestrictedUser,
            dtDb,
            [provider],
            blobStorage: blobStorage,
            flsResolver: flsResolver
        );
        var deniedFls = await orchFlsRestricted.DownloadArtifactAsync(job.Id, "export");
        deniedFls.IsFailure.Should().BeTrue();
        deniedFls.Error.Type.Should().Be(ErrorType.Forbidden);

        // Downloader 3: full matching clearance succeeds
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        var allowedDownload = await orchFlsRestricted.DownloadArtifactAsync(job.Id, "export");
        allowedDownload.IsSuccess.Should().BeTrue();
        await allowedDownload.Value.Content.DisposeAsync();
    }

    [Fact]
    public async Task RedactSensitiveRawCells_Presets_Templates_AndPass2SelfFk_EnforceSecurityBoundaries()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.manage",
                "datatransfer.jobs.view",
                "node.import",
                "node.create",
                "node.view",
            ]
        // Deliberately missing "node.update" and restricted on "Salary"
        );
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var nodeProvider = new StubEntityProvider(
            entityKey: "test.node",
            displayNameEn: "Org Nodes",
            requiredFeatureKey: "Node.Enabled",
            moduleImportFeatureKey: "Node.Import",
            requiredImportPerm: "node.import",
            requiredExportPerm: "node.export",
            requiredCreatePerm: "node.create",
            requiredUpdatePerm: "node.update",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Code",
                    "Code",
                    "الرمز",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
                new DataExchangeColumnDescriptor(
                    "ParentCode",
                    "Parent Code",
                    "الأب",
                    DataExchangeColumnType.Lookup,
                    LookupEntityKey: "test.node"
                ),
                new DataExchangeColumnDescriptor(
                    "Salary",
                    "Salary",
                    "الراتب",
                    DataExchangeColumnType.Decimal
                ),
                new DataExchangeColumnDescriptor(
                    "CreatedAtUtc",
                    "Created At",
                    "تاريخ الإنشاء",
                    DataExchangeColumnType.DateTime,
                    Direction: DataExchangeFieldDirection.ExportOnly
                ),
            ],
            validateRow: (row, _) =>
                row.Values.TryGetValue("Code", out var c) && c == "BAD"
                    ?
                    [
                        new DataExchangeRowValidationError(
                            row.RowNumber,
                            row.SheetName,
                            "Code",
                            "INVALID_CODE",
                            "Bad code"
                        ),
                    ]
                    : []
        );

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(["Salary"], StringComparer.OrdinalIgnoreCase))
            );

        var blobStorage = new FaultInjectableBlobStorage();
        var (orchestrator, _, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [nodeProvider],
            blobStorage: blobStorage,
            flsResolver: flsResolver
        );

        // 1. SavePresetAsync blocks FLS-restricted, HardDenied, and ExportOnly columns
        var flsPreset = await orchestrator.SavePresetAsync(
            new SaveMappingPresetRequestDto(
                null,
                "test.node",
                "Illegal FLS Preset",
                DataExchangeImportMode.Insert,
                [new DataExchangeColumnMapping("SalaryCol", "Salary")]
            )
        );
        flsPreset.IsFailure.Should().BeTrue();

        var hardDeniedPreset = await orchestrator.SavePresetAsync(
            new SaveMappingPresetRequestDto(
                null,
                "test.node",
                "Illegal Secret Preset",
                DataExchangeImportMode.Insert,
                [new DataExchangeColumnMapping("SecretCol", "PasswordHash")]
            )
        );
        hardDeniedPreset.IsFailure.Should().BeTrue();

        var exportOnlyPreset = await orchestrator.SavePresetAsync(
            new SaveMappingPresetRequestDto(
                null,
                "test.node",
                "Illegal ExportOnly Preset",
                DataExchangeImportMode.Insert,
                [new DataExchangeColumnMapping("CreatedCol", "CreatedAtUtc")]
            )
        );
        exportOnlyPreset.IsFailure.Should().BeTrue();

        // 2. Unmapped restricted ("Salary"), unmapped hard-denied ("PasswordHash"), and formula header ("=1+1")
        //    must be redacted/neutralized in rejected workbook, and Pass 2 self-FK without node.update is rejected!
        using var wbStream = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Nodes");
            ws.Cell(1, 1).Value = "Code";
            ws.Cell(1, 2).Value = "Parent Code";
            ws.Cell(1, 3).Value = "Salary";
            ws.Cell(1, 4).Value = "PasswordHash";
            ws.Cell(1, 5).Value = "=1+1";

            ws.Cell(2, 1).Value = "ROOT";
            ws.Cell(2, 2).Value = "";
            ws.Cell(2, 3).Value = "99999";
            ws.Cell(2, 4).Value = "hash-secret-root";
            ws.Cell(2, 5).Value = "note1";

            ws.Cell(3, 1).Value = "CHILD";
            ws.Cell(3, 2).Value = "ROOT"; // Triggers Pass 2 self-FK update, which requires node.update!
            ws.Cell(3, 3).Value = "88888";
            ws.Cell(3, 4).Value = "hash-secret-child";
            ws.Cell(3, 5).Value = "note2";

            ws.Cell(4, 1).Value = "BAD";
            ws.Cell(4, 2).Value = "";
            ws.Cell(4, 3).Value = "77777";
            ws.Cell(4, 4).Value = "hash-secret-bad";
            ws.Cell(4, 5).Value = "note3";

            wb.SaveAs(wbStream);
        }
        wbStream.Position = 0;

        var inspected = await orchestrator.InspectUploadAsync(
            "test.node",
            wbStream,
            "nodes.xlsx",
            multiSheet: false
        );
        inspected.IsSuccess.Should().BeTrue();

        var importRes = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspected.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "nodes.xlsx",
                EntityKey: "test.node",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings:
                [
                    new DataExchangeColumnMapping("Code", "Code"),
                    new DataExchangeColumnMapping("Parent Code", "ParentCode"),
                ],
                SheetMappings: null,
                RunInBackground: false
            )
        );

        importRes.IsSuccess.Should().BeTrue();
        importRes.Value.HasRejectedWorkbook.Should().BeTrue();
        // Both BAD row and CHILD Pass-2 self-FK update without node.update must be recorded in rejected rows
        importRes.Value.RejectedRows.Should().BeGreaterThanOrEqualTo(2);

        var job = await dtDb.Jobs.AsNoTracking().SingleAsync(j => j.Id == importRes.Value.JobId);
        await using var rejectedStream = await blobStorage.DownloadAsync(
            "data-transfer",
            job.RejectedBlobKey!
        );
        rejectedStream.Should().NotBeNull();
        using var rejectedWb = new XLWorkbook(rejectedStream!);
        var rejectedSheet = rejectedWb.Worksheet(1);

        var headers = Enumerable
            .Range(1, rejectedSheet.LastColumnUsed()!.ColumnNumber())
            .Select(col => rejectedSheet.Cell(1, col).GetString())
            .ToList();

        // Formula header "=1+1" must be neutralized with quote-prefix text formatting (HasFormula == false, IncludeQuotePrefix == true)
        var formulaHeaderCol = headers.IndexOf("=1+1") + 1;
        if (formulaHeaderCol > 0)
        {
            var formulaHeaderCell = rejectedSheet.Cell(1, formulaHeaderCol);
            formulaHeaderCell.HasFormula.Should().BeFalse();
            formulaHeaderCell.Style.IncludeQuotePrefix.Should().BeTrue();
        }

        var salaryCol = headers.IndexOf("Salary") + 1;
        var pwdCol = headers.IndexOf("PasswordHash") + 1;
        salaryCol.Should().BeGreaterThan(0);
        pwdCol.Should().BeGreaterThan(0);

        for (var r = 2; r <= rejectedSheet.LastRowUsed()!.RowNumber(); r++)
        {
            rejectedSheet.Cell(r, salaryCol).GetString().Should().Be("[REDACTED]");
            rejectedSheet.Cell(r, pwdCol).GetString().Should().Be("[REDACTED]");
        }

        // 3. GenerateTemplateAsync requires RequiredImportPermission ("node.import")
        var viewerOnly = new ScopedTestCurrentUser(
            tenantId,
            permissions: ["datatransfer.jobs.view", "node.view"]
        );
        var (viewerOrch, _, _) = CreateOrchestrator(tenantId, viewerOnly, dtDb, [nodeProvider]);
        var deniedTemplate = await viewerOrch.GenerateTemplateAsync(
            "test.node",
            "xlsx",
            "en",
            multiSheet: false,
            entityKeys: null
        );
        deniedTemplate.IsFailure.Should().BeTrue();
        deniedTemplate.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task PolymorphicLookupEntityKey_ExternalKeyUpdate_AndCompositeNaturalKey_WorkAcrossChunks()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(tenantId, allPermissions: true);
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var existingOrgId = Guid.NewGuid();
        dtDb.ExternalLegacyKeyMaps.Add(
            new ExternalLegacyKeyMap
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityKey = "contacts.organization",
                ExternalKey = "ORG-EXT-1",
                InternalEntityId = existingOrgId,
            }
        );
        await dtDb.SaveChangesAsync();

        var personProvider = new StubEntityProvider(
            entityKey: "contacts.person",
            displayNameEn: "People",
            requiredFeatureKey: "Contact.Enabled",
            moduleImportFeatureKey: "Contact.Import",
            requiredImportPerm: "contact.import",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "FullName",
                    "Full Name",
                    "الاسم",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ]
        );

        var orgProvider = new StubEntityProvider(
            entityKey: "contacts.organization",
            displayNameEn: "Organizations",
            requiredFeatureKey: "Contact.Enabled",
            moduleImportFeatureKey: "Contact.Import",
            requiredImportPerm: "contact.import",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "LegalName",
                    "Legal Name",
                    "الاسم القانوني",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ]
        );

        var capturedPayloads = new List<DataExchangeRowPayload>();
        var contactPointProvider = new StubEntityProvider(
            entityKey: "contacts.contact-point",
            displayNameEn: "Contact Points",
            requiredFeatureKey: "Contact.Enabled",
            moduleImportFeatureKey: "Contact.Import",
            requiredImportPerm: "contact.import",
            parentKeys: ["contacts.person", "contacts.organization"],
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "ContactRef",
                    "Contact Reference",
                    "مرجع الطرف",
                    DataExchangeColumnType.Lookup,
                    IsRequired: true,
                    IsNaturalKey: true,
                    LookupEntityKey: "contacts.person,contacts.organization"
                ),
                new DataExchangeColumnDescriptor(
                    "Type",
                    "Type",
                    "النوع",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
                new DataExchangeColumnDescriptor(
                    "Value",
                    "Value",
                    "القيمة",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ],
            onExecuteChunk: rows => capturedPayloads.AddRange(rows)
        );

        var lookupRegistry = Substitute.For<IEntityLookupRegistry>();
        var personId = Guid.NewGuid();
        IReadOnlyDictionary<string, EntityLookupItem> personHits = new Dictionary<
            string,
            EntityLookupItem
        >(StringComparer.OrdinalIgnoreCase)
        {
            ["Ahmed Zizo"] = new(personId, "Ahmed Zizo", null, true),
        };
        IReadOnlyDictionary<string, EntityLookupItem> emptyHits = new Dictionary<
            string,
            EntityLookupItem
        >(StringComparer.OrdinalIgnoreCase);

        lookupRegistry
            .ResolveByNaturalKeysBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(personHits));
        lookupRegistry
            .ResolveByNaturalKeysBatchAsync(
                "contacts.organization",
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(emptyHits));

        var (orchestrator, _, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [personProvider, orgProvider, contactPointProvider],
            lookupRegistry: lookupRegistry,
            registeredEntityKeys: ["contacts.person", "contacts.organization"]
        );

        // Two rows share ContactRef="Ahmed Zizo" with distinct Type+Value -> composite natural key must allow BOTH;
        // Third row references ORG-EXT-1 via ExternalLegacyKeyMaps in Upsert mode -> resolves to existingOrgId;
        // Fourth row duplicates Row 1 (ContactRef + Type + Value) -> rejected as DUPLICATE_COMPOSITE_KEY!
        var csvText =
            "ContactRef,Type,Value\n"
            + "Ahmed Zizo,Email,zizo@zamalek.sc\n"
            + "Ahmed Zizo,Phone,+201000000001\n"
            + "ORG-EXT-1,Email,hq@zamalek.sc\n"
            + "Ahmed Zizo,Email,zizo@zamalek.sc\n";

        using var csvStream = new MemoryStream(Encoding.UTF8.GetBytes(csvText));
        var inspected = await orchestrator.InspectUploadAsync(
            "contacts.contact-point",
            csvStream,
            "contacts.csv",
            multiSheet: false
        );
        inspected.IsSuccess.Should().BeTrue();

        var mappings = new List<DataExchangeColumnMapping>
        {
            new("ContactRef", "ContactRef"),
            new("Type", "Type"),
            new("Value", "Value"),
        };

        var importRes = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspected.Value.UploadId,
                Format: "csv",
                OriginalFileName: "contacts.csv",
                EntityKey: "contacts.contact-point",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: mappings,
                SheetMappings: null,
                RunInBackground: false
            )
        );

        importRes.IsSuccess.Should().BeTrue();
        importRes.Value.CommittedRows.Should().Be(3);
        importRes.Value.RejectedRows.Should().Be(1);

        capturedPayloads.Should().HaveCount(3);
        capturedPayloads[0].ResolvedLookups["ContactRef"].Should().Be(personId);
        capturedPayloads[1].ResolvedLookups["ContactRef"].Should().Be(personId);
        capturedPayloads[2].ResolvedLookups["ContactRef"].Should().Be(existingOrgId);
    }

    [Fact]
    public void DataTransferCommands_Validators_ConcurrencyEntities_AndOracleMigration_SatisfyWave2Invariants()
    {
        using var streamA1 = new MemoryStream("Email\na@b.com\n"u8.ToArray());
        using var streamA2 = new MemoryStream("Email\na@b.com\n"u8.ToArray());
        using var streamB = new MemoryStream("Email\ndifferent@b.com\n"u8.ToArray());
        streamA1.Position = 4;

        var inspectA1 = new InspectDataExchangeUploadCommand(
            "crm.lead",
            streamA1,
            "leads.csv",
            false,
            "idem-1"
        );
        var inspectA2 = new InspectDataExchangeUploadCommand(
            "crm.lead",
            streamA2,
            "leads.csv",
            false,
            "idem-1"
        );
        var inspectB = new InspectDataExchangeUploadCommand(
            "crm.lead",
            streamB,
            "leads.csv",
            false,
            "idem-1"
        );

        var hashA1 = inspectA1.ComputePayloadHash();
        streamA1
            .Position.Should()
            .Be(4, "ComputePayloadHash must restore original stream Position");
        hashA1.Should().Be(inspectA2.ComputePayloadHash());
        hashA1.Should().NotBe(inspectB.ComputePayloadHash());

        ((IIdempotentCommand)inspectA1).IsResponseCacheable.Should().BeTrue();
        ((IIdempotentCommand)inspectA1).BypassBusinessTransaction.Should().BeTrue();

        var exportCmd = new ExecuteDataExchangeExportCommand(
            new DataExchangeExportRequestDto("crm.lead"),
            "idem-2"
        );
        ((IIdempotentCommand)exportCmd).IsResponseCacheable.Should().BeFalse();
        ((IIdempotentCommand)exportCmd).BypassBusinessTransaction.Should().BeTrue();

        (
            (IIdempotentCommand)
                new EnqueueDataExchangeExportCommand(
                    new DataExchangeExportRequestDto("crm.lead"),
                    "idem-3"
                )
        )
            .IsResponseCacheable.Should()
            .BeTrue();
        ((IIdempotentCommand)new CancelDataTransferJobCommand(Guid.NewGuid(), "idem-4"))
            .IsResponseCacheable.Should()
            .BeTrue();
        ((IIdempotentCommand)new SetDefaultDataExchangePresetCommand(Guid.NewGuid(), "idem-5"))
            .IsResponseCacheable.Should()
            .BeTrue();
        (
            (IIdempotentCommand)
                new SaveDataExchangePresetCommand(
                    new SaveMappingPresetRequestDto(
                        null,
                        "crm.lead",
                        "Preset",
                        DataExchangeImportMode.Insert,
                        [new("A", "B")]
                    ),
                    "idem-6"
                )
        )
            .IsResponseCacheable.Should()
            .BeTrue();

        var importCmd = new ExecuteDataExchangeImportCommand(
            new DataExchangeExecuteImportRequestDto(
                Guid.NewGuid(),
                "xlsx",
                "f.xlsx",
                "crm.lead",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.OneTimeAutoPassword,
                false,
                "UTC",
                [new("A", "B")],
                null,
                false
            ),
            "idem-secret"
        );
        ((IIdempotentCommand)importCmd).IsResponseCacheable.Should().BeFalse();

        // Validators
        var templateVal = new GenerateDataExchangeTemplateQueryValidator();
        templateVal
            .Validate(new GenerateDataExchangeTemplateQuery("crm.lead", "xls", "en", false, null))
            .IsValid.Should()
            .BeFalse();
        templateVal
            .Validate(new GenerateDataExchangeTemplateQuery("crm.lead", "xlsx", "de", false, null))
            .IsValid.Should()
            .BeFalse();
        templateVal
            .Validate(new GenerateDataExchangeTemplateQuery("crm.lead", "xlsx", "ar", false, null))
            .IsValid.Should()
            .BeTrue();

        var dryRunVal = new DryRunDataExchangeQueryValidator();
        dryRunVal
            .Validate(
                new DryRunDataExchangeQuery(
                    new DataExchangeDryRunRequestDto(
                        Guid.NewGuid(),
                        "xlsx",
                        "crm.lead",
                        false,
                        DataExchangeImportMode.Insert,
                        DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                        false,
                        "Invalid/Timezone_999",
                        [new("Email", "Email")],
                        null
                    )
                )
            )
            .IsValid.Should()
            .BeFalse();

        // Optimistic concurrency entities
        var job = new DataTransferJob { EntityKey = "crm.lead" };
        var initialJobRv = job.RowVersion!.ToArray();
        job.AdvanceRowVersion();
        job.RowVersion.Should().NotEqual(initialJobRv);

        var preset = new SavedMappingPreset { EntityKey = "crm.lead", Name = "Default" };
        var initialPresetRv = preset.RowVersion!.ToArray();
        preset.AdvanceRowVersion();
        preset.RowVersion.Should().NotEqual(initialPresetRv);

        // Oracle migration must not emit invalid filtered unique index syntax on TENANT_ID
        var backendRoot = FindBackendRoot();
        var oracleMigrationPath = Path.Combine(
            AppContext.BaseDirectory,
            "RetainedMigrations",
            "DataTransfer",
            "Oracle",
            "20261114221337_AddUniqueExternalLegacyKeyMapIndex.cs"
        );
        var oracleSnapshotPath = Path.Combine(
            backendRoot,
            "src",
            "Modules",
            "DataTransfer",
            "DataTransfer.Infrastructure",
            "Migrations",
            "Oracle",
            "OracleDataTransferDbContextModelSnapshot.cs"
        );
        File.ReadAllText(oracleMigrationPath).Should().NotContain("IS NOT NULL");
        var init = new global::DataTransfer.Infrastructure.Migrations.Oracle.Init
        {
            ActiveProvider = "Oracle.EntityFrameworkCore",
        };
        var index = init
            .UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.CreateIndexOperation>()
            .Single(i =>
                i.Table == "external_legacy_key_maps"
                && i.Columns.SequenceEqual(new[] { "TENANT_ID", "ENTITY_KEY", "EXTERNAL_KEY" })
            );
        Assert.Equal("DATATRANSFER", index.Schema);
        Assert.True(index.IsUnique);
        Assert.Null(index.Filter);
        File.ReadAllText(oracleSnapshotPath)
            .Should()
            .NotContain("HasFilter(\"\\\"TENANT_ID\\\" IS NOT NULL\")");
    }

    [Fact]
    public async Task DownloadArtifactAsync_WhenSelectedColumnsNullOrSnapshotMissing_EnforcesConfidentialAndCustomFieldFls()
    {
        var tenantId = Guid.NewGuid();
        var highPrivCreator = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "lead.export",
                "lead.view",
                "custom-fields.view-sensitive",
            ]
        );
        await using var dtDb = CreateDataTransferDb(tenantId, highPrivCreator);

        var provider = new StubEntityProvider(
            entityKey: "crm.lead",
            displayNameEn: "Leads",
            requiredFeatureKey: "CRM.Enabled",
            moduleImportFeatureKey: "CRM.DataImport",
            requiredImportPerm: "lead.import",
            requiredExportPerm: "lead.export",
            requiredViewPerm: "lead.view",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Email",
                    "Email",
                    "البريد",
                    DataExchangeColumnType.Email
                ),
            ]
        );

        var blobStorage = new FaultInjectableBlobStorage();
        var exportBlobKey = $"exports/{tenantId:N}/full-export.xlsx";
        await blobStorage.UploadAsync(
            "data-transfer",
            exportBlobKey,
            new MemoryStream([1, 2, 3, 4]),
            "application/octet-stream"
        );

        // Full export (SelectedColumns == null) created by privileged actor where entity has ONLY a Confidential custom field
        var creatorSnapshot = DataExchangeAmbientContext.Capture(highPrivCreator)!;
        var fullExportJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "crm.lead",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ActorSnapshotJson = JsonSerializer.Serialize(creatorSnapshot, WebJson),
            MappingJson = JsonSerializer.Serialize(
                new DataExchangeExportRequestDto("crm.lead", "xlsx", "en", SelectedColumns: null),
                WebJson
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(12),
        };
        // Legacy/missing snapshot job (ActorSnapshotJson == null) must also fail closed when downloader lacks custom-fields.view-sensitive or has FLS
        var missingSnapshotJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = "crm.lead",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ActorSnapshotJson = null,
            MappingJson = null,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(12),
        };
        dtDb.Jobs.AddRange(fullExportJob, missingSnapshotJob);
        await dtDb.SaveChangesAsync();

        // Simulate real bridge returning Confidential custom field only when ambient creator has CanViewSensitiveCustomFields
        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync("crm.lead", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var ambient = DataExchangeAmbientContext.Current;
                var canSeeConfidential =
                    ambient is not null
                    && (ambient.CanViewSensitiveCustomFields || ambient.IsSystemProtectedUser);
                return canSeeConfidential
                    ? new[]
                    {
                        new DataExchangeColumnDescriptor(
                            "cf:vip_passport",
                            "VIP Passport",
                            "جواز",
                            DataExchangeColumnType.CustomField
                        ),
                    }
                    : Array.Empty<DataExchangeColumnDescriptor>();
            });

        // 1. Unprivileged downloader (!custom-fields.view-sensitive): blocked on BOTH full export AND missing-snapshot job!
        var lowPrivUser = new ScopedTestCurrentUser(
            tenantId,
            permissions: ["datatransfer.jobs.view", "lead.export", "lead.view"]
        );
        var (lowPrivOrch, _, _) = CreateOrchestrator(
            tenantId,
            lowPrivUser,
            dtDb,
            [provider],
            blobStorage: blobStorage,
            customFieldBridge: cfBridge
        );
        (await lowPrivOrch.DownloadArtifactAsync(fullExportJob.Id, "export"))
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (await lowPrivOrch.DownloadArtifactAsync(missingSnapshotJob.Id, "export"))
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);

        // 2. Downloader WITH custom-fields.view-sensitive, but FLS restricts custom field "cf_restricted" on full export (SelectedColumns == null) -> blocked!
        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(
                    new HashSet<string>(["cf_restricted"], StringComparer.OrdinalIgnoreCase)
                )
            );
        var cfRestrictedUser = new ScopedTestCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "lead.export",
                "lead.view",
                "custom-fields.view-sensitive",
            ]
        );
        var (flsOrch, _, _) = CreateOrchestrator(
            tenantId,
            cfRestrictedUser,
            dtDb,
            [provider],
            blobStorage: blobStorage,
            flsResolver: flsResolver,
            customFieldBridge: cfBridge
        );
        var deniedCfFls = await flsOrch.DownloadArtifactAsync(fullExportJob.Id, "export");
        deniedCfFls.IsFailure.Should().BeTrue();
        deniedCfFls.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task QueuedImportAndExportJobs_WhenInfraOrDbExceptionOccurs_SanitizesErrorSummary()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(tenantId, allPermissions: true);
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var crashingImportProvider = new StubEntityProvider(
            entityKey: "test.boom",
            displayNameEn: "Boom Import",
            requiredFeatureKey: "Boom.Enabled",
            moduleImportFeatureKey: "Boom.Import",
            requiredImportPerm: "boom.import",
            requiredExportPerm: "boom.export",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Code",
                    "Code",
                    "الرمز",
                    DataExchangeColumnType.String,
                    IsRequired: true
                ),
            ],
            onExecuteChunk: _ =>
                throw new InvalidOperationException(
                    "FATAL: SQL Server connection string Password=supersecret; bucket=internal-r2 failed"
                )
        );

        var blobStorage = new FaultInjectableBlobStorage();
        var (orchestrator, _, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [crashingImportProvider],
            blobStorage: blobStorage
        );

        // Enqueue background import (>250 rows via RunInBackground)
        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("Code\nA-1\n"));
        var inspect = await orchestrator.InspectUploadAsync(
            "test.boom",
            csv,
            "boom.csv",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var importEnqueue = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "boom.csv",
                "test.boom",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: [new("Code", "Code")],
                SheetMappings: null,
                RunInBackground: true
            )
        );
        importEnqueue.IsSuccess.Should().BeTrue();
        var importJobId = importEnqueue.Value.JobId;

        var processedImport = await orchestrator.ProcessSingleJobAsync(importJobId);
        processedImport.Should().BeFalse();

        var failedImportJob = await dtDb.Jobs.AsNoTracking().SingleAsync(j => j.Id == importJobId);
        failedImportJob.Status.Should().Be(DataTransferJobStatus.Failed);
        failedImportJob.ErrorSummary.Should().NotContain("Password=supersecret");
        failedImportJob.ErrorSummary.Should().NotContain("internal-r2");
        failedImportJob
            .ErrorSummary.Should()
            .Be("Unexpected processing failure. Quota hold has been released.");

        // Background export hitting storage transport failure -> sanitized storage outage summary (not raw bucket/endpoint details)
        var exportEnqueue = await orchestrator.EnqueueExportAsync(
            new DataExchangeExportRequestDto("test.boom", "xlsx", "en")
        );
        exportEnqueue.IsSuccess.Should().BeTrue();
        var exportJobId = exportEnqueue.Value.Id;

        blobStorage.ThrowOnUpload = new HttpRequestException(
            "S3 PutObject https://secret-internal.r2.cloudflarestorage.com returned 403 InvalidAccessKeyId"
        );
        var processedExport = await orchestrator.ProcessSingleJobAsync(exportJobId);
        processedExport.Should().BeTrue();

        var failedExportJob = await dtDb.Jobs.AsNoTracking().SingleAsync(j => j.Id == exportJobId);
        failedExportJob.Status.Should().Be(DataTransferJobStatus.Failed);
        failedExportJob
            .ErrorSummary.Should()
            .NotContain("secret-internal.r2.cloudflarestorage.com");
        failedExportJob.ErrorSummary.Should().NotContain("InvalidAccessKeyId");
        failedExportJob.ErrorSummary.Should().Be("Temporary file storage outage. Please retry.");
    }

    [Fact]
    public async Task ExecuteImportAsync_WhenPostCommitCustomFieldFailsAfterWasCreated_ConfirmsCreatedQuotaSlot()
    {
        var tenantId = Guid.NewGuid();
        var user = new ScopedTestCurrentUser(tenantId, allPermissions: true);
        await using var dtDb = CreateDataTransferDb(tenantId, user);

        var leaseId = Guid.NewGuid();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, "Test.Entity.Max", Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 10, 10));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                "Test.Entity.Max",
                Arg.Any<int>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => new QuotaReservationLeaseResult(
                true,
                leaseId,
                ci.ArgAt<int>(2),
                10,
                10,
                null
            ));

        // Post-commit ApplyBatchPatchAsync rejects row 2 AFTER StubEntityProvider already returned WasCreated = true
        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync(
                "test.quota-entity",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new DataExchangeColumnDescriptor(
                    "cf:ref_field",
                    "Ref",
                    "مرجع",
                    DataExchangeColumnType.CustomField
                ),
            ]);
        cfBridge
            .ValidateBatchAsync(
                "test.quota-entity",
                Arg.Any<string>(),
                Arg.Any<IReadOnlySet<string>>(),
                Arg.Any<IReadOnlyList<CustomFieldBatchValidationItem>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<DataExchangeRowValidationError>());
        cfBridge
            .ApplyBatchPatchAsync(
                "test.quota-entity",
                Arg.Any<string>(),
                Arg.Any<IReadOnlySet<string>>(),
                Arg.Any<IReadOnlyList<CustomFieldBatchRowInput>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new DataExchangeRowValidationError(
                    2,
                    "test.quota-entity",
                    "cf:ref_field",
                    "CUSTOM_FIELD_REFERENCE_INVALID",
                    "Target inaccessible."
                ),
            ]);

        var provider = new StubEntityProvider(
            entityKey: "test.quota-entity",
            displayNameEn: "Quota Entity",
            requiredFeatureKey: "QuotaEntity.Enabled",
            moduleImportFeatureKey: "QuotaEntity.Import",
            requiredImportPerm: "quota.import",
            quotaResourceType: "Test.Entity.Max",
            columns:
            [
                new DataExchangeColumnDescriptor(
                    "Code",
                    "Code",
                    "الرمز",
                    DataExchangeColumnType.String,
                    IsRequired: true,
                    IsNaturalKey: true
                ),
            ]
        );

        var (orchestrator, _, _) = CreateOrchestrator(
            tenantId,
            user,
            dtDb,
            [provider],
            quotaCounter: quotaCounter,
            customFieldBridge: cfBridge
        );

        using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes("Code,Ref\nENT-1,missing-ref\nENT-2,\n")
        );
        var inspect = await orchestrator.InspectUploadAsync(
            "test.quota-entity",
            csv,
            "quota.csv",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var importRes = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "quota.csv",
                "test.quota-entity",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings: [new("Code", "Code"), new("Ref", "cf:ref_field")],
                SheetMappings: null,
                RunInBackground: false
            )
        );
        importRes.IsSuccess.Should().BeTrue();
        importRes.Value.RejectedRows.Should().Be(1);

        // Both ENT-1 and ENT-2 were physically created in the provider before cf:ref_field post-commit failure;
        // ReconcileReservationLeaseAsync must confirm 2 slots rather than under-confirming 1!
        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseId, 2, Arg.Any<CancellationToken>());
    }

    // ─── Test Helpers ────────────────────────────────────────────────────────

    private static string FindBackendRoot(
        [System.Runtime.CompilerServices.CallerFilePath] string callerFilePath = ""
    )
    {
        foreach (
            var seed in new[]
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory(),
                Path.GetDirectoryName(callerFilePath),
            }
        )
        {
            if (string.IsNullOrWhiteSpace(seed))
                continue;

            var dir = new DirectoryInfo(seed);
            while (
                dir is not null && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx"))
            )
                dir = dir.Parent;

            if (dir is not null)
                return dir.FullName;
        }

        throw new InvalidOperationException("Could not locate SCRIPE-Backend root.");
    }

    private static PostgreSqlDataTransferDbContext CreateDataTransferDb(
        Guid tenantId,
        ICurrentUser currentUser
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static (
        DataExchangeOrchestrator Orchestrator,
        IFeatureChecker FeatureChecker,
        IBlobStorage BlobStorage
    ) CreateOrchestrator(
        Guid tenantId,
        ICurrentUser currentUser,
        PostgreSqlDataTransferDbContext dtDb,
        IEnumerable<IEntityDataExchangeProvider> providers,
        IBlobStorage? blobStorage = null,
        IRestrictedFieldsResolver? flsResolver = null,
        IEntityLookupRegistry? lookupRegistry = null,
        IEnumerable<string>? registeredEntityKeys = null,
        IQuotaCounterService? quotaCounter = null,
        ICustomFieldBatchDataExchangeBridge? customFieldBridge = null
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var effectiveQuota = quotaCounter ?? Substitute.For<IQuotaCounterService>();
        if (quotaCounter is null)
        {
            effectiveQuota
                .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
            effectiveQuota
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
        }

        var effectiveFls = flsResolver ?? Substitute.For<IRestrictedFieldsResolver>();
        if (flsResolver is null)
        {
            effectiveFls
                .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                    Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase))
                );
        }

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);
        if (registeredEntityKeys is not null)
        {
            foreach (var key in registeredEntityKeys)
                entityTypeRegistry.IsRegistered(key).Returns(true);
        }

        var effectiveCustomFieldBridge =
            customFieldBridge ?? new NoOpCustomFieldBatchDataExchangeBridge();

        var userInfoResolver = Substitute.For<IUserInfoResolver>();
        userInfoResolver
            .IsActiveUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var userPermissionCache = Substitute.For<IUserPermissionCache>();
        userPermissionCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(currentUser.Permissions, StringComparer.OrdinalIgnoreCase)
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

        var storage = blobStorage ?? new FaultInjectableBlobStorage();
        var orchestrator = new DataExchangeOrchestrator(
            dtDb,
            providers,
            new SpreadsheetStreamEngine(),
            storage,
            currentUser,
            featureChecker,
            effectiveQuota,
            effectiveFls,
            effectiveCustomFieldBridge,
            entityTypeRegistry,
            lookupRegistry ?? Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            userInfoResolver: userInfoResolver,
            userPermissionCache: userPermissionCache,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache
        );

        return (orchestrator, featureChecker, storage);
    }

    private sealed class StubEntityProvider(
        string entityKey,
        string displayNameEn,
        string requiredFeatureKey,
        string moduleImportFeatureKey,
        string requiredImportPerm,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        string requiredExportPerm = "test.export",
        string requiredCreatePerm = "test.create",
        string requiredUpdatePerm = "test.update",
        string requiredViewPerm = "test.view",
        string? quotaResourceType = null,
        bool supportsOnboarding = false,
        IReadOnlyList<string>? parentKeys = null,
        Func<
            DataExchangeRowPayload,
            DataExchangeExecutionContext,
            IReadOnlyList<DataExchangeRowValidationError>
        >? validateRow = null,
        Action<IReadOnlyList<DataExchangeRowPayload>>? onExecuteChunk = null
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => entityKey;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: entityKey,
                    OwningModule: "Test",
                    DisplayNameEn: displayNameEn,
                    DisplayNameAr: displayNameEn,
                    DescriptionEn: displayNameEn,
                    DescriptionAr: displayNameEn,
                    RequiredFeatureKey: requiredFeatureKey,
                    ModuleImportFeatureKey: moduleImportFeatureKey,
                    RequiredImportPermission: requiredImportPerm,
                    RequiredExportPermission: requiredExportPerm,
                    RequiredCreatePermission: requiredCreatePerm,
                    RequiredUpdatePermission: requiredUpdatePerm,
                    RequiredViewPermission: requiredViewPerm,
                    QuotaResourceType: quotaResourceType,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: supportsOnboarding,
                    SupportedModes:
                    [
                        DataExchangeImportMode.Insert,
                        DataExchangeImportMode.Update,
                        DataExchangeImportMode.Upsert,
                    ],
                    ParentEntityKeys: parentKeys ?? [],
                    Columns: columns
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) =>
            ValueTask.FromResult(
                validateRow is not null
                    ? validateRow(row, context)
                    : (IReadOnlyList<DataExchangeRowValidationError>)[]
            );

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        )
        {
            onExecuteChunk?.Invoke(rows);
            var outcomes = rows.Select(r => new DataExchangeRowOutcome(
                    r.RowNumber,
                    Success: true,
                    EntityId: Guid.NewGuid(),
                    WasCreated: context.Mode != DataExchangeImportMode.Update,
                    ExternalKey: r.ExternalKey,
                    ErrorCode: null,
                    ErrorColumn: null,
                    ErrorMessage: null
                ))
                .ToList();
            return ValueTask.FromResult(
                new DataExchangeChunkResult(outcomes, outcomes.Count(o => o.WasCreated))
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

    private sealed class FaultInjectableBlobStorage : IBlobStorage
    {
        private readonly ConcurrentDictionary<(string Container, string Key), byte[]> _blobs =
            new();
        private int _stagingDownloads;
        private int _corruptStartingFromAttempt;
        public Exception? ThrowOnUpload { get; set; }

        public void ResetStagingDownloadCount(int corruptStartingFromAttempt)
        {
            _stagingDownloads = 0;
            _corruptStartingFromAttempt = corruptStartingFromAttempt;
        }

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            if (ThrowOnUpload is not null)
                throw ThrowOnUpload;

            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            _blobs[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        )
        {
            if (
                _corruptStartingFromAttempt > 0
                && fileName.StartsWith("staging/", StringComparison.OrdinalIgnoreCase)
            )
            {
                var attempt = Interlocked.Increment(ref _stagingDownloads);
                if (attempt >= _corruptStartingFromAttempt)
                    throw new InvalidDataException("Simulated corrupt ZIP archive entry header.");
            }

            return _blobs.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);
        }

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

    private sealed class ScopedTestCurrentUser : ICurrentUser
    {
        private readonly Guid _tenantId;
        private readonly bool _allPermissions;
        private readonly HashSet<string> _permissions;

        public ScopedTestCurrentUser(
            Guid tenantId,
            IEnumerable<string>? permissions = null,
            bool allPermissions = false
        )
        {
            _tenantId = tenantId;
            _allPermissions = allPermissions;
            _permissions =
                permissions?.ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "wave2-tester";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => _allPermissions;
        public bool IsSystemProtectedUser => _allPermissions;
        public Guid? TenantId => _tenantId;
        public Guid? ClaimTenantId => _tenantId;
        public string? TenantHierarchyPath => $"/{_tenantId}/";
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => _tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => _permissions;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "DataTransferCoreHardeningTests";

        public bool HasPermission(string permission) =>
            _allPermissions || _permissions.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            targetTenantId == _tenantId && HasPermission(permission);

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == _tenantId;

        public bool HasRole(string role) => role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class NonZeroStartSeekableStream : MemoryStream
    {
        public NonZeroStartSeekableStream(byte[] bytes, int initialOffset)
            : base(bytes, writable: false)
        {
            Position = initialOffset;
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

        public void Dispose() { }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter
            ) => messages.Enqueue(formatter(state, exception));
        }
    }
}
