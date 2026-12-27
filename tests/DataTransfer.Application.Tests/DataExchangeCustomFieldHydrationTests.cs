using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Infrastructure.DataExchange;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.DataExchange;
using Core.Domain.Primitives;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Regression tests verifying custom-field (<c>cf:*</c>) export hydration for providers that emit
/// encrypted <c>Id</c> tokens or omit <c>Id</c> when deselected, while ensuring internal transient
/// keys and raw internal entity <see cref="Guid"/>s never leak into generated exports.
/// </summary>
public sealed class DataExchangeCustomFieldHydrationTests
{
    [Fact]
    public async Task ExecuteExportAsync_WhenProviderEmitsEncryptedId_DecryptsInMemoryAndHydratesCustomFields()
    {
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var idEnc = CreatePrefixIdEncryption();
        var encryptedId = idEnc.Encrypt(entityId);

        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync("test.encrypted", "test", Arg.Any<CancellationToken>())
            .Returns([
                new DataExchangeColumnDescriptor(
                    "cf:jersey_number",
                    "Jersey Number",
                    "رقم القميص",
                    DataExchangeColumnType.String
                ),
            ]);
        cfBridge
            .GetExportValuesBatchAsync(
                "test.encrypted",
                "test",
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null && ids.Count == 1 && ids.Contains(entityId)
                ),
                Arg.Any<IReadOnlySet<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, IReadOnlyDictionary<string, string?>>
                {
                    [entityId] = new Dictionary<string, string?> { ["cf:jersey_number"] = "10" },
                }
            );

        var provider = new StubEncryptedExportProvider("test.encrypted", _ => new Dictionary<
            string,
            string?
        >
        {
            ["Id"] = encryptedId,
            ["FullName"] = "Omar Hassan",
        });

        var orchestrator = BuildOrchestrator(tenantId, [provider], cfBridge, idEnc);
        var result = await orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "test.encrypted",
                Format: "xlsx",
                Locale: "en",
                SelectedColumns: ["Id", "FullName", "cf:jersey_number"]
            )
        );

        result.IsSuccess.Should().BeTrue();
        using var wb = new XLWorkbook(new MemoryStream(result.Value.Bytes));
        var ws = wb.Worksheet(1);
        var headers = Enumerable.Range(1, 3).Select(c => ws.Cell(1, c).GetString()).ToList();
        headers.Should().BeEquivalentTo(["ID", "Full Name", "Jersey Number"]);
        ws.Cell(2, 1).GetString().Should().Be(encryptedId);
        ws.Cell(2, 2).GetString().Should().Be("Omar Hassan");
        ws.Cell(2, 3).GetString().Should().Be("10");

        var allStrings = ws.CellsUsed().Select(c => c.GetString()).ToList();
        allStrings.Should().NotContain(entityId.ToString());
    }

    [Fact]
    public async Task ExecuteExportAsync_WhenIdIsDeselectedAndProviderEmitsTransientKey_HydratesCustomFieldsAndStripsInternalKeys()
    {
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var idEnc = CreatePrefixIdEncryption();

        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync("test.transient", "test", Arg.Any<CancellationToken>())
            .Returns([
                new DataExchangeColumnDescriptor(
                    "cf:jersey_number",
                    "Jersey Number",
                    "رقم القميص",
                    DataExchangeColumnType.String
                ),
            ]);
        cfBridge
            .GetExportValuesBatchAsync(
                "test.transient",
                "test",
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null && ids.Count == 1 && ids.Contains(entityId)
                ),
                Arg.Any<IReadOnlySet<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, IReadOnlyDictionary<string, string?>>
                {
                    [entityId] = new Dictionary<string, string?> { ["cf:jersey_number"] = "10" },
                }
            );

        var provider = new StubEncryptedExportProvider("test.transient", _ => new Dictionary<
            string,
            string?
        >
        {
            ["__scripe_internal_entity_id"] = entityId.ToString(),
            ["__scripe_internal_extra"] = "secret-internal-value",
            ["FullName"] = "Youssef Karim",
        });

        var orchestrator = BuildOrchestrator(tenantId, [provider], cfBridge, idEnc);
        var result = await orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "test.transient",
                Format: "csv",
                Locale: "en",
                SelectedColumns: ["FullName", "cf:jersey_number"]
            )
        );

        result.IsSuccess.Should().BeTrue();
        var csv = Encoding.UTF8.GetString(result.Value.Bytes);
        csv.Should().Contain("Full Name");
        csv.Should().Contain("Jersey Number");
        csv.Should().Contain("Youssef Karim");
        csv.Should().Contain("10");
        csv.Should().NotContain("__scripe_internal_");
        csv.Should().NotContain("secret-internal-value");
        csv.Should().NotContain(entityId.ToString());
    }

    [Fact]
    public async Task ExecuteExportAsync_AcademyAthleteProvider_WithDeselectedIdAndCustomField_HydratesCustomFieldsWithoutLeakingRawGuid()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var idEnc = CreatePrefixIdEncryption();

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            ContactId = Guid.NewGuid(),
            MembershipNumber = "ATH-00042",
            QrCodeToken = "secret-qr",
            IntakeDate = new DateOnly(2026, 1, 1),
            FirstNameEn = "Ziad",
            LastNameEn = "Nabil",
            FirstNameAr = "زياد",
            LastNameAr = "نبيل",
            DateOfBirth = new DateOnly(2002, 4, 10),
            IsMinor = false,
            PrimaryBranchId = branchId,
            PhoneNumber = "+201001234567",
            Status = "Active",
        };

        var athleteRepo = CreateRepoStub([athlete]);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([branchId]);

        var fls = CreateEmptyFlsResolver();
        var academyProvider = new AcademyAthleteDataExchangeProvider(
            athleteRepo,
            Substitute.For<IAcademyUnitOfWork>(),
            Substitute.For<IAthleteNumberGenerator>(),
            Substitute.For<IContactsContract>(),
            Substitute.For<ISportsCoreContract>(),
            Substitute.For<IFeatureChecker>(),
            CreateUser(tenantId),
            scopeResolver,
            idEnc,
            fls
        );

        var cfBridge = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        cfBridge
            .GetCustomFieldColumnsAsync(
                "academy.athlete",
                "academy-athletes",
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new DataExchangeColumnDescriptor(
                    "cf:shirt_size",
                    "Shirt Size",
                    "مقاس القميص",
                    DataExchangeColumnType.String
                ),
            ]);
        cfBridge
            .GetExportValuesBatchAsync(
                "academy.athlete",
                "academy-athletes",
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null && ids.Count == 1 && ids.Contains(athleteId)
                ),
                Arg.Any<IReadOnlySet<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, IReadOnlyDictionary<string, string?>>
                {
                    [athleteId] = new Dictionary<string, string?> { ["cf:shirt_size"] = "XL" },
                }
            );

        var orchestrator = BuildOrchestrator(tenantId, [academyProvider], cfBridge, idEnc);
        var result = await orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: "academy.athlete",
                Format: "xlsx",
                Locale: "en",
                SelectedColumns: ["FirstNameEn", "cf:shirt_size"]
            )
        );

        var descResult = await orchestrator.GetEntityDescriptorAsync("academy.athlete");
        descResult.IsSuccess.Should().BeTrue();
        var firstNameCol = descResult.Value.Descriptor.Columns.First(c => c.Key == "FirstNameEn");
        var firstNameHeader = !string.IsNullOrWhiteSpace(firstNameCol.DisplayNameEn)
            ? firstNameCol.DisplayNameEn
            : firstNameCol.Key;

        result.IsSuccess.Should().BeTrue();
        using var wb = new XLWorkbook(new MemoryStream(result.Value.Bytes));
        var ws = wb.Worksheet(1);
        var headers = Enumerable.Range(1, 2).Select(c => ws.Cell(1, c).GetString()).ToList();
        headers.Should().BeEquivalentTo([firstNameHeader, "Shirt Size"]);
        ws.Cell(2, 1).GetString().Should().Be("Ziad");
        ws.Cell(2, 2).GetString().Should().Be("XL");

        var allCellValues = ws.CellsUsed().Select(c => c.GetString()).ToList();
        allCellValues.Should().NotContain(athleteId.ToString());
        allCellValues
            .Should()
            .NotContain(s => s.Contains("__scripe_internal_", StringComparison.Ordinal));
    }

    private static DataExchangeOrchestrator BuildOrchestrator(
        Guid tenantId,
        IEnumerable<IEntityDataExchangeProvider> providers,
        ICustomFieldBatchDataExchangeBridge cfBridge,
        IIdEncryptionService idEncryption
    )
    {
        var user = CreateUser(tenantId);
        var options = new DbContextOptionsBuilder<SqlServerDataTransferDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var db = new SqlServerDataTransferDbContext(options, new DatabaseOptions(), user);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(true);

        return new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            Substitute.For<IBlobStorage>(),
            user,
            featureChecker,
            quotaCounter,
            CreateEmptyFlsResolver(),
            cfBridge,
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            idEncryption: idEncryption
        );
    }

    private static ICurrentUser CreateUser(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSystemProtectedUser.Returns(true);
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Permissions.Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        user.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        user.BoundGrants.Returns([]);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        user.CanAccessTenant(tenantId).Returns(true);
        return user;
    }

    private static IRestrictedFieldsResolver CreateEmptyFlsResolver()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static IAcademyRepository<TEntity> CreateRepoStub<TEntity>(List<TEntity> items)
        where TEntity : Entity<Guid>
    {
        var repo = Substitute.For<IAcademyRepository<TEntity>>();
        repo.AsNoTracking().Returns(_ => items.AsQueryable());
        repo.FindAsync(Arg.Any<Expression<Func<TEntity, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                items.Where(ci.ArgAt<Expression<Func<TEntity, bool>>>(0).Compile()).ToList()
            );
        return repo;
    }

    private static IIdEncryptionService CreatePrefixIdEncryption()
    {
        var svc = Substitute.For<IIdEncryptionService>();
        svc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc:" + ci.ArgAt<Guid>(0).ToString("N"));
        svc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.ArgAt<string>(0);
                if (
                    raw is not null
                    && raw.StartsWith("enc:", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw[4..], "N", out var g)
                )
                {
                    return (Guid?)g;
                }
                return null;
            });
        return svc;
    }

    private sealed class StubEncryptedExportProvider(
        string entityKey,
        Func<DataExchangeExportQuery, IReadOnlyDictionary<string, string?>> rowFactory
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
                    DisplayNameEn: "Records",
                    DisplayNameAr: "السجلات",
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
                            "Id",
                            "ID",
                            "المعرف",
                            DataExchangeColumnType.String,
                            IsAutoGenerated: true,
                            IsMappable: false,
                            Direction: DataExchangeFieldDirection.ExportOnly
                        ),
                        new DataExchangeColumnDescriptor(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String
                        ),
                    ]
                )
            );

        public ValueTask<int> GetCurrentUsageCountAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) => ValueTask.FromResult(1);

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
            yield return rowFactory(query);
        }
    }
}
