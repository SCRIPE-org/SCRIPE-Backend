using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.Configuration;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Unit tests verifying Slice 1 DataExchange enhancements:
/// deterministic <c>SchemaFingerprint</c> population on entity descriptors,
/// <c>job.TimeZoneId</c> honoring during wall-clock date/timestamp validation,
/// and Pass-2 self-referencing FK cancellation and error outcome capture.
/// </summary>
public sealed class DataExchangeSlicesAndTimezoneTests
{
    [Fact]
    public async Task GetEntityDescriptorAsync_PopulatesDeterministicSchemaFingerprintMatchingStreamEngine()
    {
        var tenantId = Guid.NewGuid();
        var user = new TestCurrentUser(
            tenantId,
            ["datatransfer.jobs.view", "test.view", "test.export"]
        );
        await using var db = CreateDb(tenantId, user);
        var provider = new SelfFkTestProvider([
            new DataExchangeColumnDescriptor(
                "Code",
                "Code",
                "الرمز",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNaturalKey: true
            ),
            new DataExchangeColumnDescriptor(
                "JoinedAt",
                "Joined At",
                "تاريخ الانضمام",
                DataExchangeColumnType.DateTime,
                IsRequired: true
            ),
        ]);

        var orchestrator = CreateOrchestrator(db, user, [provider]);
        var res = await orchestrator.GetEntityDescriptorAsync("test.member");

        res.IsSuccess.Should().BeTrue();
        res.Value.SchemaFingerprint.Should().NotBeNullOrWhiteSpace();
        res.Value.SchemaFingerprint.Should()
            .Be(SpreadsheetStreamEngine.ComputeSchemaFingerprint(res.Value.Descriptor.Columns));
    }

    [Fact]
    public async Task ExecuteImportAsync_WhenTransformTimeZoneAbsent_HonorsJobTimeZoneId()
    {
        var tenantId = Guid.NewGuid();
        var user = new TestCurrentUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ]
        );
        await using var db = CreateDb(tenantId, user);
        var capturedDates = new List<string?>();
        var provider = new SelfFkTestProvider(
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
                    "JoinedAt",
                    "Joined At",
                    "تاريخ الانضمام",
                    DataExchangeColumnType.DateTime,
                    IsRequired: true
                ),
            ],
            onExecuteChunk: (rows, _) =>
            {
                foreach (var r in rows)
                {
                    capturedDates.Add(r.Values["JoinedAt"]);
                }
                return rows.Select(r => new DataExchangeRowOutcome(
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
            }
        );

        var orchestrator = CreateOrchestrator(db, user, [provider]);

        // Use a fixed non-DST-ambiguous timezone (+03:00 Asia/Riyadh) for deterministic offset verification.
        var csv = "Code,JoinedAt\nMEM-1,2026-01-15 12:00:00\n";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var inspect = await orchestrator.InspectUploadAsync(
            "test.member",
            stream,
            "members.csv",
            false
        );
        inspect.IsSuccess.Should().BeTrue();

        var import = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "csv",
                OriginalFileName: "members.csv",
                EntityKey: "test.member",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "Asia/Riyadh",
                Mappings:
                [
                    new DataExchangeColumnMapping("Code", "Code"),
                    new DataExchangeColumnMapping("JoinedAt", "JoinedAt"),
                ],
                SheetMappings: null,
                RunInBackground: false
            )
        );

        import.IsSuccess.Should().BeTrue();
        import.Value.CommittedRows.Should().Be(1);
        capturedDates.Should().HaveCount(1);
        DateTime
            .Parse(capturedDates[0]!, null, System.Globalization.DateTimeStyles.RoundtripKind)
            .ToUniversalTime()
            .Should()
            .Be(new DateTime(2026, 1, 15, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task ExecuteImportAsync_Pass2SelfFk_CapturesRejectedOutcomesInRejectedWorkbook()
    {
        var tenantId = Guid.NewGuid();
        var user = new TestCurrentUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "test.import",
                "test.create",
                "test.update",
                "test.view",
            ]
        );
        await using var db = CreateDb(tenantId, user);
        var invocationCount = 0;

        var provider = new SelfFkTestProvider(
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
                    "الرمز الأب",
                    DataExchangeColumnType.Lookup,
                    IsRequired: false,
                    LookupEntityKey: "test.member"
                ),
            ],
            onExecuteChunk: (rows, ctx) =>
            {
                invocationCount++;
                // Pass 1 (Insert/Upsert): both parent and child succeed.
                if (ctx.Mode != DataExchangeImportMode.Update)
                {
                    return rows.Select(r => new DataExchangeRowOutcome(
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
                }

                // Pass 2 (Update self-FK): simulate cyclic parent rejection on child row.
                return rows.Select(r => new DataExchangeRowOutcome(
                        r.RowNumber,
                        Success: false,
                        EntityId: null,
                        WasCreated: false,
                        ExternalKey: r.ExternalKey,
                        ErrorCode: "SELF_CYCLE_DETECTED",
                        ErrorColumn: "ParentCode",
                        ErrorMessage: "Self-referencing hierarchy cycle is not permitted."
                    ))
                    .ToList();
            }
        );

        var orchestrator = CreateOrchestrator(db, user, [provider]);

        // Child appears BEFORE parent in the sheet so Pass 2 self-FK update is triggered.
        var csv = "Code,ParentCode\nCHILD-1,PARENT-1\nPARENT-1,\n";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var inspect = await orchestrator.InspectUploadAsync(
            "test.member",
            stream,
            "members.csv",
            false
        );
        inspect.IsSuccess.Should().BeTrue();

        var import = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "csv",
                OriginalFileName: "members.csv",
                EntityKey: "test.member",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: "UTC",
                Mappings:
                [
                    new DataExchangeColumnMapping("Code", "Code"),
                    new DataExchangeColumnMapping("ParentCode", "ParentCode"),
                ],
                SheetMappings: null,
                RunInBackground: false
            )
        );

        import.IsSuccess.Should().BeTrue();
        invocationCount.Should().Be(2);
        import.Value.RejectedRows.Should().Be(1);
        import.Value.HasRejectedWorkbook.Should().BeTrue();
        import.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);

        var download = await orchestrator.DownloadArtifactAsync(import.Value.JobId, "rejected");
        download.IsSuccess.Should().BeTrue();
        var inspectRejected = await new SpreadsheetStreamEngine().ValidateAndInspectAsync(
            download.Value.Content,
            download.Value.FileName
        );
        inspectRejected
            .Sheets[0]
            .SampleRows.Should()
            .ContainSingle(r => r.Values.Any(v => v == "SELF_CYCLE_DETECTED"));
    }

    private static PostgreSqlDataTransferDbContext CreateDb(Guid tenantId, ICurrentUser user)
    {
        var opts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase($"dt-slice1-{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new PostgreSqlDataTransferDbContext(
            opts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            user
        );
    }

    private static DataExchangeOrchestrator CreateOrchestrator(
        DataTransferDbContext db,
        ICurrentUser user,
        IEnumerable<IEntityDataExchangeProvider> providers
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue));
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
                100,
                100,
                null
            ));

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        var typeReg = Substitute.For<IEntityTypeRegistry>();
        var lookupReg = Substitute.For<IEntityLookupRegistry>();
        lookupReg
            .ResolveByNaturalKeysBatchAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyDictionary<string, EntityLookupItem>>(
                    new Dictionary<string, EntityLookupItem>()
                )
            );

        return new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            new InMemoryBlobStorage(),
            user,
            featureChecker,
            quotaCounter,
            flsResolver,
            cfBridge,
            typeReg,
            lookupReg,
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            options: Options.Create(new DataTransferOptions())
        );
    }

    private sealed class SelfFkTestProvider(
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        Func<
            IReadOnlyList<DataExchangeRowPayload>,
            DataExchangeExecutionContext,
            IReadOnlyList<DataExchangeRowOutcome>
        >? onExecuteChunk = null
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.member";

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: "test.member",
                    OwningModule: "Test",
                    DisplayNameEn: "Members",
                    DisplayNameAr: "الأعضاء",
                    DescriptionEn: "Members",
                    DescriptionAr: "الأعضاء",
                    RequiredFeatureKey: "Test.Enabled",
                    ModuleImportFeatureKey: "Test.Import",
                    RequiredImportPermission: "test.import",
                    RequiredExportPermission: "test.export",
                    RequiredCreatePermission: "test.create",
                    RequiredUpdatePermission: "test.update",
                    RequiredViewPermission: "test.view",
                    QuotaResourceType: null,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes:
                    [
                        DataExchangeImportMode.Insert,
                        DataExchangeImportMode.Update,
                        DataExchangeImportMode.Upsert,
                    ],
                    ParentEntityKeys: [],
                    Columns: columns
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
            var outcomes = onExecuteChunk is not null
                ? onExecuteChunk(rows, context)
                : rows.Select(r => new DataExchangeRowOutcome(
                        r.RowNumber,
                        true,
                        Guid.NewGuid(),
                        context.Mode != DataExchangeImportMode.Update,
                        r.ExternalKey,
                        null,
                        null,
                        null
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

    private sealed class TestCurrentUser(Guid tenantId, IEnumerable<string> perms) : ICurrentUser
    {
        private readonly HashSet<string> _perms = perms.ToHashSet(StringComparer.OrdinalIgnoreCase);

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "slice1-tester";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => $"/{tenantId}/";
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["User"];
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
            role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }
}
