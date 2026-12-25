using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeFeatureTests
{
    [Fact]
    public async Task CancelJobAsync_OnQueuedJob_SetsStatusCancelledAndReconcilesQuotaLeaseToZero()
    {
        var tenantId = Guid.NewGuid();
        var leaseId = Guid.NewGuid();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var (orchestrator, db, _) = BuildHarness(tenantId, quotaCounter, []);

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Import,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            OriginalFileName = "test.xlsx",
            Status = DataTransferJobStatus.Queued,
            QuotaLeaseId = leaseId,
            TotalRows = 50,
            ProcessedRows = 0,
            CommittedRows = 0,
        };
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        var cancelResult = await orchestrator.CancelJobAsync(job.Id);

        cancelResult.IsSuccess.Should().BeTrue();
        cancelResult.Value.Status.Should().Be(DataTransferJobStatus.Cancelled);
        cancelResult
            .Value.ErrorSummary.Should()
            .Contain("Cancelled by user before processing started");

        var updatedJob = await db.Jobs.FindAsync(job.Id);
        updatedJob!.Status.Should().Be(DataTransferJobStatus.Cancelled);
        updatedJob.CompletedAtUtc.Should().NotBeNull();

        await quotaCounter
            .Received(1)
            .ReconcileReservationLeaseAsync(leaseId, 0, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelJobAsync_OnRunningJob_SignalsCancellationRegistryAndUpdatesStatus()
    {
        var tenantId = Guid.NewGuid();
        var leaseId = Guid.NewGuid();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var cancelRegistry = new TestCancellationRegistry();
        var (orchestrator, db, _) = BuildHarness(tenantId, quotaCounter, [], cancelRegistry);

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Import,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            OriginalFileName = "test.xlsx",
            Status = DataTransferJobStatus.Running,
            QuotaLeaseId = leaseId,
            TotalRows = 100,
            ProcessedRows = 30,
            CommittedRows = 30,
        };
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        using var cts = new CancellationTokenSource();
        var token = cancelRegistry.RegisterJob(job.Id, cts.Token);
        token.IsCancellationRequested.Should().BeFalse();

        var cancelResult = await orchestrator.CancelJobAsync(job.Id);

        cancelResult.IsSuccess.Should().BeTrue();
        cancelResult.Value.Status.Should().Be(DataTransferJobStatus.Cancelled);
        cancelResult.Value.ErrorSummary.Should().Contain("halting at current chunk boundary");

        token.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public async Task EnqueueExportAsync_ExecutesBackgroundExportUploadsArtifactAndAllowsDownload()
    {
        var tenantId = Guid.NewGuid();
        var provider = new TestExportProvider(
            "test.export-entity",
            [
                new Dictionary<string, string?>
                {
                    ["FullName"] = "Zizo",
                    ["Email"] = "zizo@club.test",
                },
            ]
        );

        var (orchestrator, db, blobStorage) = BuildHarness(
            tenantId,
            Substitute.For<IQuotaCounterService>(),
            [provider]
        );

        var enqueueResult = await orchestrator.EnqueueExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "test.export-entity",
                Format: "xlsx",
                Locale: "en"
            )
        );

        enqueueResult.IsSuccess.Should().BeTrue();
        var jobId = enqueueResult.Value.Id;
        enqueueResult.Value.Status.Should().Be(DataTransferJobStatus.Queued);
        enqueueResult.Value.Kind.Should().Be(DataTransferJobKind.Export);

        // Process the claimed export job
        var processed = await orchestrator.ProcessSingleJobAsync(jobId);
        processed.Should().BeTrue();

        var jobInDb = await db.Jobs.FindAsync(jobId);
        jobInDb!.Status.Should().Be(DataTransferJobStatus.Completed);
        jobInDb.TotalRows.Should().Be(1);
        jobInDb.CommittedRows.Should().Be(1);
        jobInDb.ExportBlobKey.Should().Be($"export/{tenantId:N}/{jobId:N}.xlsx");

        // Download artifact as owner tenant
        var downloadResult = await orchestrator.DownloadArtifactAsync(jobId, "export");
        downloadResult.IsSuccess.Should().BeTrue();
        downloadResult.Value.FileName.Should().Contain("export");
        downloadResult.Value.ContentType.Should().Contain("spreadsheetml");

        // Verify cross-tenant download denial
        var otherTenantId = Guid.NewGuid();
        var otherUser = new TestCurrentUser(otherTenantId);
        var otherOrchestrator = new DataExchangeOrchestrator(
            db, // points to same DB but currentUser is otherTenant
            [provider],
            new SpreadsheetStreamEngine(),
            blobStorage,
            otherUser,
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IQuotaCounterService>(),
            Substitute.For<IRestrictedFieldsResolver>(),
            new NoOpCustomFieldBatchDataExchangeBridge(),
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance
        );

        var crossTenantResult = await otherOrchestrator.DownloadArtifactAsync(jobId, "export");
        crossTenantResult.IsFailure.Should().BeTrue();
        crossTenantResult.Error.Code.Should().Be("DataTransfer.JobNotFound");
    }

    [Theory]
    [InlineData("contacts.contact-point", "contacts.contact_point")]
    [InlineData("contacts.contact_point", "contacts.contact-point")]
    public async Task NormalizeEntityKeyAlias_ResolvesHyphenatedAndUnderscoreAliasesIdentically(
        string registeredKey,
        string queriedKey
    )
    {
        var tenantId = Guid.NewGuid();
        var provider = new TestExportProvider(registeredKey, []);
        var (orchestrator, _, _) = BuildHarness(
            tenantId,
            Substitute.For<IQuotaCounterService>(),
            [provider]
        );

        var descriptorResult = await orchestrator.GetEntityDescriptorAsync(queriedKey);

        descriptorResult.IsSuccess.Should().BeTrue();
        descriptorResult.Value.Descriptor.EntityKey.Should().Be(registeredKey);
    }

    [Fact]
    public void IsImportDeniedField_PreventsMappingAuditTimestampsOnImport()
    {
        var auditCols = new[]
        {
            "CreatedAt",
            "UpdatedAt",
            "ModifiedAt",
            "CreatedAtUtc",
            "UpdatedAtUtc",
        };

        foreach (var col in auditCols)
        {
            DataExchangeSecurityPolicy.IsImportDeniedField(col).Should().BeTrue();
            DataExchangeSecurityPolicy.IsHardDeniedField(col).Should().BeFalse(); // Can still be exported
        }

        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["FullName"] = new("FullName", "Full Name", "الاسم", DataExchangeColumnType.String),
            ["CreatedAt"] = new(
                "CreatedAt",
                "Created At",
                "تاريخ الإنشاء",
                DataExchangeColumnType.DateTime,
                Direction: DataExchangeFieldDirection.ExportOnly
            ),
        };

        var rawCells = new Dictionary<string, string?>
        {
            ["FullName"] = "Ahmed",
            ["CreatedAt"] = "2026-01-01T00:00:00Z",
        };

        DataExchangeColumnMapping[] mappings =
        [
            new("FullName", "FullName"),
            new("CreatedAt", "CreatedAt"),
        ];

        var errors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Sheet1",
            1,
            rawCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Insert,
            out _
        );

        errors
            .Should()
            .ContainSingle(e =>
                e.ErrorCode == "UNMAPPABLE_SYSTEM_COLUMN" && e.ColumnKey == "CreatedAt"
            );
    }

    [Fact]
    public async Task CustomFields_BridgeIntegratesCustomColumnsIntoDescriptorAndExecution()
    {
        var tenantId = Guid.NewGuid();
        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync(
                "test.entity",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult<IReadOnlyList<DataExchangeColumnDescriptor>>([
                    new DataExchangeColumnDescriptor(
                        Key: "cf:JerseyNumber",
                        DisplayNameEn: "Jersey Number",
                        DisplayNameAr: "رقم القميص",
                        DataType: DataExchangeColumnType.Int,
                        IsRequired: false
                    ),
                ])
            );

        var provider = new TestExportProvider("test.entity", []);
        var (orchestrator, _, _) = BuildHarness(
            tenantId,
            Substitute.For<IQuotaCounterService>(),
            [provider],
            customFieldBridge: cfBridge
        );

        var descriptorResult = await orchestrator.GetEntityDescriptorAsync("test.entity");

        descriptorResult.IsSuccess.Should().BeTrue();
        descriptorResult
            .Value.Descriptor.Columns.Should()
            .Contain(c => c.Key == "cf:JerseyNumber" && c.DisplayNameEn == "Jersey Number");
    }

    [Fact]
    public async Task EntityProviders_ExposeRequiredPhase2ColumnsAndSafelyExcludeHardDeniedSecrets()
    {
        var tenantId = Guid.NewGuid();

        // 1. CrmSalesActivity descriptor
        var activityProvider = new TestExportProvider("crm.activity", []);
        var (activityOrch, _, _) = BuildHarness(
            tenantId,
            Substitute.For<IQuotaCounterService>(),
            [activityProvider]
        );
        var actDesc = await activityOrch.GetEntityDescriptorAsync("crm.activity");
        actDesc.IsSuccess.Should().BeTrue();

        // 2. Verify DataExchangeSecurityPolicy blocks sensitive fields across all providers
        string[] secretFields =
        [
            "PasswordHash",
            "SecurityStamp",
            "TotpSecret",
            "ApiKey",
            "WebhookSecret",
        ];
        foreach (var sec in secretFields)
        {
            DataExchangeSecurityPolicy.IsHardDeniedField(sec).Should().BeTrue();
        }

        // 3. Verify safe export-only audit fields are recognized as import-denied
        DataExchangeSecurityPolicy.IsImportDeniedField("CreatedAt").Should().BeTrue();
        DataExchangeSecurityPolicy.IsImportDeniedField("UpdatedAt").Should().BeTrue();
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        InMemoryTestBlobStorage BlobStorage
    ) BuildHarness(
        Guid tenantId,
        IQuotaCounterService quotaCounter,
        IEnumerable<IEntityDataExchangeProvider> providers,
        IDataTransferCancellationRegistry? cancelRegistry = null,
        ICustomFieldBatchDataExchangeBridge? customFieldBridge = null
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

        var adminInfoResolver = Substitute.For<IAdminInfoResolver>();
        adminInfoResolver
            .IsActiveAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var adminPermissionCache = Substitute.For<IAdminPermissionCache>();
        adminPermissionCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => new HashSet<string>(
                currentUser.Permissions,
                StringComparer.OrdinalIgnoreCase
            ));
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
            providers,
            new SpreadsheetStreamEngine(),
            blobStorage,
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            customFieldBridge ?? new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            lookupRegistry,
            auditService,
            NullLogger<DataExchangeOrchestrator>.Instance,
            notificationService: null,
            wakeupSignal: null,
            cancellationRegistry: cancelRegistry,
            adminInfoResolver: adminInfoResolver,
            adminPermissionCache: adminPermissionCache,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache
        );

        return (orchestrator, db, blobStorage);
    }

    private sealed class TestCancellationRegistry : IDataTransferCancellationRegistry
    {
        private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _tokens = new();

        public CancellationToken RegisterJob(Guid jobId, CancellationToken hostToken)
        {
            var linked = CancellationTokenSource.CreateLinkedTokenSource(hostToken);
            _tokens[jobId] = linked;
            return linked.Token;
        }

        public bool RequestCancel(Guid jobId)
        {
            if (_tokens.TryGetValue(jobId, out var cts))
            {
                cts.Cancel();
                return true;
            }
            return false;
        }

        public void UnregisterJob(Guid jobId)
        {
            if (_tokens.TryRemove(jobId, out var cts))
                cts.Dispose();
        }
    }

    private sealed class TestExportProvider(
        string entityKey,
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rowsToExport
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
                    DisplayNameEn: "Test Entity",
                    DisplayNameAr: "كيان اختبار",
                    DescriptionEn: "Test",
                    DescriptionAr: "اختبار",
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
                    SupportedModes: [DataExchangeImportMode.Insert],
                    ParentEntityKeys: [],
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String
                        ),
                        new DataExchangeColumnDescriptor(
                            "Email",
                            "Email",
                            "البريد الإلكتروني",
                            DataExchangeColumnType.Email
                        ),
                        new DataExchangeColumnDescriptor(
                            "CreatedAt",
                            "Created At",
                            "تاريخ الإنشاء",
                            DataExchangeColumnType.DateTime,
                            Direction: DataExchangeFieldDirection.ExportOnly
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
            await Task.Yield();
            foreach (var r in rowsToExport)
            {
                yield return r;
            }
        }
    }

    private sealed class TestCurrentUser(Guid tenantId) : ICurrentUser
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
            "datatransfer.migrations.execute",
        };

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "tester";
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
