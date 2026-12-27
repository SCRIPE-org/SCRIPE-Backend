using System.Runtime.CompilerServices;
using System.Text;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeSecurityPolicyAndScopeTests
{
    private sealed class SensitiveDtoSample
    {
        [AstraSensitive]
        public string? InternalNotes { get; init; }

        [AstraRedact]
        public string? NationalNumber { get; init; }

        public string? PublicDisplayName { get; init; }
    }

    [Theory]
    [InlineData("PasswordHash", true)]
    [InlineData("WebhookSecret", true)]
    [InlineData("ApiKey", true)]
    [InlineData("TotpSecret", true)]
    [InlineData("RowVersion", true)]
    [InlineData("CustomApiKeyHeader", true)]
    [InlineData("FullName", false)]
    [InlineData("Email", false)]
    [InlineData("PhoneNumber", false)]
    public void IsHardDeniedField_BlocksCredentialsSecretsAndSystemFields(
        string fieldName,
        bool expectedDenied
    )
    {
        DataExchangeSecurityPolicy.IsHardDeniedField(fieldName).Should().Be(expectedDenied);
    }

    [Fact]
    public void IsHardDeniedField_BlocksPropertiesMarkedWithAstraSensitiveOrAstraRedact()
    {
        var sensitiveProp = typeof(SensitiveDtoSample).GetProperty(
            nameof(SensitiveDtoSample.InternalNotes)
        );
        var redactProp = typeof(SensitiveDtoSample).GetProperty(
            nameof(SensitiveDtoSample.NationalNumber)
        );
        var publicProp = typeof(SensitiveDtoSample).GetProperty(
            nameof(SensitiveDtoSample.PublicDisplayName)
        );

        DataExchangeSecurityPolicy
            .IsHardDeniedField(nameof(SensitiveDtoSample.InternalNotes), sensitiveProp)
            .Should()
            .BeTrue();
        DataExchangeSecurityPolicy
            .IsHardDeniedField(nameof(SensitiveDtoSample.NationalNumber), redactProp)
            .Should()
            .BeTrue();
        DataExchangeSecurityPolicy
            .IsHardDeniedField(nameof(SensitiveDtoSample.PublicDisplayName), publicProp)
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task InspectUploadAsync_WhenDataTransferAccessDisabled_ReturnsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, _, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: [], // DataTransfer.Access disabled
            permissions: ["test.import", "test.create", "test.update"]
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("Name\nOmar\n"));
        var res = await orchestrator.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("FeatureDisabled");
    }

    [Fact]
    public async Task InspectUploadAsync_WhenDataTransferImportDisabled_ReturnsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, _, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: ["DataTransfer.Access", "TestModule.Enabled", "TestModule.BulkImport"],
            permissions: ["test.import", "test.create", "test.update"]
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("Name\nOmar\n"));
        var res = await orchestrator.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("FeatureDisabled");
    }

    [Fact]
    public async Task InspectUploadAsync_WhenModuleImportFeatureDisabled_ReturnsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, _, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: ["DataTransfer.Access", "DataTransfer.Import", "TestModule.Enabled"], // missing TestModule.BulkImport
            permissions: ["test.import", "test.create", "test.update"]
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("Name\nOmar\n"));
        var res = await orchestrator.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("FeatureDisabled");
        res.Error.Message.Should().Contain("TestModule.BulkImport");
    }

    [Fact]
    public async Task ExecuteImportAsync_EnforcesCompoundPbacForImportCreateAndUpdateModes()
    {
        var tenantId = Guid.NewGuid();
        var allFeatures = new[]
        {
            "DataTransfer.Access",
            "DataTransfer.Import",
            "TestModule.Enabled",
            "TestModule.BulkImport",
        };

        // 1. Has .import + .create, missing .update -> Insert allowed, Upsert blocked
        var (orchCreateOnly, _, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: allFeatures,
            permissions: ["test.import", "test.create"]
        );

        using var csv = new MemoryStream(Encoding.UTF8.GetBytes("FullName\nOmar\n"));
        var inspect = await orchCreateOnly.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var mapping = new[] { new DataExchangeColumnMapping("FullName", "FullName") };

        var upsertBlocked = await orchCreateOnly.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "players.csv",
                "test.player",
                false,
                DataExchangeImportMode.Upsert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                mapping,
                null
            )
        );
        upsertBlocked.IsFailure.Should().BeTrue();
        upsertBlocked.Error.Code.Should().Be("DataTransfer.Forbidden");
        upsertBlocked.Error.Message.Should().Contain("test.update");

        var insertAllowed = await orchCreateOnly.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "csv",
                "players.csv",
                "test.player",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                mapping,
                null
            )
        );
        insertAllowed.IsSuccess.Should().BeTrue();

        // 2. Has .import + .update, missing .create -> Insert blocked
        var (orchUpdateOnly, _, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: allFeatures,
            permissions: ["test.import", "test.update"]
        );
        csv.Position = 0;
        var inspect2 = await orchUpdateOnly.InspectUploadAsync(
            "test.player",
            csv,
            "players.csv",
            multiSheet: false
        );
        inspect2.IsSuccess.Should().BeTrue();

        var insertBlocked = await orchUpdateOnly.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect2.Value.UploadId,
                "csv",
                "players.csv",
                "test.player",
                false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                mapping,
                null
            )
        );
        insertBlocked.IsFailure.Should().BeTrue();
        insertBlocked.Error.Code.Should().Be("DataTransfer.Forbidden");
        insertBlocked.Error.Message.Should().Contain("test.create");
    }

    [Fact]
    public async Task GetEntityDescriptorAndExportAsync_StripsRestrictedFlsColumnsAndPassesRestrictedSetToProvider()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, provider, _, _) = CreateOrchestrator(
            tenantId: tenantId,
            enabledFeatures: ["DataTransfer.Access", "DataTransfer.Export", "TestModule.Enabled"],
            permissions: ["test.export", "test.view"],
            restrictedFields: ["Salary", "NationalId"]
        );

        var descResult = await orchestrator.GetEntityDescriptorAsync("test.player");
        descResult.IsSuccess.Should().BeTrue();
        descResult.Value.RestrictedFieldKeys.Should().BeEquivalentTo(["Salary", "NationalId"]);
        var descKeys = descResult.Value.Descriptor.Columns.Select(c => c.Key).ToList();
        descKeys.Should().Contain("FullName");
        descKeys.Should().NotContain("Salary");
        descKeys.Should().NotContain("NationalId");
        descKeys.Should().NotContain("PasswordHash");

        var exportResult = await orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto("test.player", Format: "csv", Locale: "en")
        );

        exportResult.IsSuccess.Should().BeTrue();
        provider.LastExportQuery.Should().NotBeNull();
        provider
            .LastExportQuery!.RestrictedFields.Should()
            .BeEquivalentTo(["Salary", "NationalId"]);
        provider.LastExportQuery.SelectedColumns.Should().NotContain("Salary");
        provider.LastExportQuery.SelectedColumns.Should().NotContain("NationalId");

        var csvText = Encoding.UTF8.GetString(exportResult.Value.Bytes);
        csvText.Should().Contain("Full Name");
        csvText.Should().NotContain("Salary");
        csvText.Should().NotContain("NationalId");
        csvText.Should().NotContain("National ID");
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        StubPlayerProvider Provider,
        PostgreSqlDataTransferDbContext Db,
        InMemoryTestBlobStorage BlobStorage
    ) CreateOrchestrator(
        Guid tenantId,
        IEnumerable<string> enabledFeatures,
        IEnumerable<string> permissions,
        IEnumerable<string>? restrictedFields = null
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var currentUser = new StubCurrentUser(tenantId, permissions);
        var db = new PostgreSqlDataTransferDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var featureSet = enabledFeatures.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(featureSet.Contains(ci.ArgAt<string>(1))));
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));

        var restrictedSet = restrictedFields is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(
                    new HashSet<string>(restrictedSet, StringComparer.OrdinalIgnoreCase)
                )
            );

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry
            .Get("test.player")
            .Returns(new EntityTypeItem("test.player", "Test", "Player", "لاعب", "test"));
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var lookupRegistry = Substitute.For<IEntityLookupRegistry>();
        var auditService = Substitute.For<IAuditService>();
        var blobStorage = new InMemoryTestBlobStorage();
        var provider = new StubPlayerProvider();

        var orchestrator = new DataExchangeOrchestrator(
            db,
            [provider],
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

        return (orchestrator, provider, db, blobStorage);
    }

    private sealed class StubPlayerProvider : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.player";
        public DataExchangeExportQuery? LastExportQuery { get; private set; }

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: EntityKey,
                    OwningModule: "Test",
                    DisplayNameEn: "Player",
                    DisplayNameAr: "لاعب",
                    DescriptionEn: "Player entity",
                    DescriptionAr: "كيان اللاعب",
                    RequiredFeatureKey: "TestModule.Enabled",
                    ModuleImportFeatureKey: "TestModule.BulkImport",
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
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                        new DataExchangeColumnDescriptor(
                            "Salary",
                            "Salary",
                            "الراتب",
                            DataExchangeColumnType.Decimal
                        ),
                        new DataExchangeColumnDescriptor(
                            "NationalId",
                            "National ID",
                            "الرقم القومي",
                            DataExchangeColumnType.String
                        ),
                        new DataExchangeColumnDescriptor(
                            "PasswordHash",
                            "Password Hash",
                            "كلمة المرور",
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
        ) =>
            ValueTask.FromResult(
                new DataExchangeChunkResult(
                    rows.Select(r => new DataExchangeRowOutcome(
                            r.RowNumber,
                            true,
                            Guid.NewGuid(),
                            true,
                            r.ExternalKey,
                            null,
                            null,
                            null
                        ))
                        .ToList(),
                    rows.Count
                )
            );

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            LastExportQuery = query;
            await Task.Yield();
            yield return new Dictionary<string, string?>
            {
                ["FullName"] = "Mahmoud Trezeguet",
                ["Salary"] = "50000",
                ["NationalId"] = "29501010101010",
            };
        }
    }

    private sealed class StubCurrentUser(Guid tenantId, IEnumerable<string> permissions)
        : ICurrentUser
    {
        private readonly HashSet<string> _perms = permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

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
        public IEnumerable<string> Permissions => _perms;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) => _perms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            _perms.Contains(permission) && targetTenantId == tenantId;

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
