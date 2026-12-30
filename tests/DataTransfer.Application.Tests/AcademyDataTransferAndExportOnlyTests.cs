using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Search;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.DataExchange;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Search;
using Core.Domain.Abstractions;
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

public sealed class AcademyDataTransferAndExportOnlyTests
{
    [Fact]
    public async Task Orchestrator_WhenEntityIsExportOnly_ReportsCanImportFalseAndBlocksImportEvenForSystemUser()
    {
        var tenantId = Guid.NewGuid();
        var provider = CreateFeesProvider(tenantId, out _, out _, out _, out _);
        var (orchestrator, _, _) = BuildOrchestrator(
            tenantId,
            [provider],
            isSystemProtectedUser: true
        );

        var catalog = await orchestrator.ListEntitiesAsync(CancellationToken.None);
        catalog.IsSuccess.Should().BeTrue();
        var feesEntry = Assert.Single(catalog.Value, x => x.EntityKey == "academy.fees-receivable");
        feesEntry.CanExport.Should().BeTrue();
        feesEntry.CanImport.Should().BeFalse();

        using var xlsx = BuildSingleSheetXlsx(
            "Data",
            ["EnrollmentId", "QuoteAmount"],
            [
                ["enc-1", "100"],
            ]
        );
        var inspect = await orchestrator.InspectUploadAsync(
            "academy.fees-receivable",
            xlsx,
            "fees.xlsx",
            multiSheet: false
        );
        inspect.IsFailure.Should().BeTrue();
        inspect.Error.Code.Should().Be("DataTransfer.ExportOnly");

        var dryRun = await orchestrator.DryRunAsync(
            new DataExchangeDryRunRequestDto(
                Guid.NewGuid(),
                "xlsx",
                "academy.fees-receivable",
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: [new("QuoteAmount", "QuoteAmount")],
                SheetMappings: null
            )
        );
        dryRun.IsFailure.Should().BeTrue();
        dryRun.Error.Code.Should().Be("DataTransfer.ExportOnly");
    }

    [Fact]
    public async Task FeesReceivableProvider_ShouldRejectImportAndExportWithEncryptedIdsFlsAndCsvFormulaGuard()
    {
        var tenantId = Guid.NewGuid();
        var provider = CreateFeesProvider(
            tenantId,
            out var enrollment,
            out var athlete,
            out var offering,
            out _
        );

        var validationErrors = await provider.ValidateRowAsync(
            new DataExchangeRowPayload("Data", 2, null, new(), new()),
            new DataExchangeExecutionContext(
                tenantId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                DataExchangeImportMode.Insert,
                new HashSet<string>(),
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                CancellationToken.None
            )
        );
        validationErrors.Should().ContainSingle(e => e.ErrorCode == "DataTransfer.ExportOnly");

        var exported = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    tenantId,
                    Search: null,
                    SelectedColumns: null,
                    Filters: null,
                    RestrictedFields: new HashSet<string>(
                        ["Notes"],
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            exported.Add(row);
        }

        var first = Assert.Single(exported);
        first["EnrollmentId"].Should().NotBe(enrollment.Id.ToString());
        first["EnrollmentId"].Should().StartWith("enc:");
        first["AthleteId"].Should().StartWith("enc:");
        first["OfferingId"].Should().StartWith("enc:");
        first["BranchId"].Should().StartWith("enc:");
        first.Should().NotContainKey("Notes");
        first["AthleteNameEn"].Should().StartWith("'=CMD(");
        first["OfferingNameEn"].Should().Be(offering.NameEn);
        first["FinanceInvoiceStatus"].Should().Be("PartiallyPaid");
        first["OutstandingAmount"].Should().Be("350");
        _ = athlete;
    }

    [Fact]
    public async Task AthleteProvider_ShouldNeverExportQrTokenAndShouldEnforceSafeguardingAndQuota()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = branchId,
            MembershipNumber = "ATH-00017",
            QrCodeToken = "SECRET_QR_TOKEN_SHOULD_NOT_EXPORT",
            FirstNameEn = "=1+1",
            LastNameEn = "Hassan",
            FirstNameAr = "عمر",
            LastNameAr = "حسن",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-12)),
            IsMinor = true,
            NationalId = "29901010101010",
            MedicalNotes = "Asthma inhaler",
            GuardianName = "Parent One",
            GuardianPhone = "+966500001111",
            Status = "Active",
        };

        var repo = CreateRepoStub([athlete]);
        var uow = Substitute.For<IAcademyUnitOfWork>();
        var numGen = Substitute.For<IAthleteNumberGenerator>();
        var contact = Substitute.For<IContactsContract>();
        var sports = Substitute.For<ISportsCoreContract>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Academy.MaxAthletes", Arg.Any<CancellationToken>())
            .Returns(1);
        var user = CreateBasicUser(tenantId, permissions: ["academy-athletes.view"]);
        var scopeResolver = CreateAllowAllBranchScopeResolver();
        var idEnc = CreatePrefixIdEncryption();
        var fls = CreateEmptyFlsResolver();

        var sut = new AcademyAthleteDataExchangeProvider(
            repo,
            uow,
            numGen,
            contact,
            sports,
            featureChecker,
            user,
            scopeResolver,
            idEnc,
            fls
        );

        var exported = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in sut.ExportRowsAsync(
                new DataExchangeExportQuery(
                    tenantId,
                    null,
                    null,
                    null,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            )
        )
        {
            exported.Add(row);
        }

        var exportedRow = Assert.Single(exported);
        exportedRow.Should().NotContainKey("QrCodeToken");
        exportedRow["Id"].Should().StartWith("enc:");
        exportedRow["FirstNameEn"].Should().StartWith("'=1+1");
        exportedRow["NationalId"].Should().BeNull();
        exportedRow["MedicalNotes"].Should().BeNull();
        exportedRow["GuardianPhone"].Should().BeNull();

        var chunkResult = await sut.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Data",
                    2,
                    null,
                    new Dictionary<string, string?>
                    {
                        ["FirstNameEn"] = "Tariq",
                        ["LastNameEn"] = "Ali",
                        ["FirstNameAr"] = "طارق",
                        ["LastNameAr"] = "علي",
                        ["DateOfBirth"] = "2012-03-04",
                        ["GuardianName"] = "Ali Senior",
                        ["GuardianPhone"] = "+966550009999",
                    },
                    new Dictionary<string, Guid>()
                ),
            ],
            new DataExchangeExecutionContext(
                tenantId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                DataExchangeImportMode.Insert,
                new HashSet<string>(),
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                CancellationToken.None
            )
        );

        var outcome = Assert.Single(chunkResult.Outcomes);
        outcome.Success.Should().BeFalse();
        outcome.ErrorCode.Should().Be("QuotaExceeded");
    }

    [Fact]
    public async Task AcademySearchCatalogExistenceLookupAndDuplicateScorer_ShouldEnforceScopeAndFls()
    {
        var registry = Substitute.For<IEntityTypeRegistry>();
        var catalog = new AcademyEntityTypeCatalog();
        catalog.Register(registry);
        registry
            .Received(9)
            .Register(
                Arg.Any<string>(),
                "Academy",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                true
            );

        var tenantId = Guid.NewGuid();
        var allowedBranch = Guid.NewGuid();
        var deniedBranch = Guid.NewGuid();

        var activeAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = allowedBranch,
            MembershipNumber = "ATH-00010",
            FirstNameEn = "Youssef",
            LastNameEn = "Karim",
            FirstNameAr = "يوسف",
            LastNameAr = "كريم",
            GuardianPhone = "+966501112233",
            IsMinor = true,
            Status = "Active",
        };
        var deletedAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = allowedBranch,
            MembershipNumber = "ATH-00011",
            FirstNameEn = "Deleted",
            LastNameEn = "Athlete",
            IsDeleted = true,
            Status = "Active",
        };
        var foreignBranchAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryBranchId = deniedBranch,
            MembershipNumber = "ATH-00012",
            FirstNameEn = "Other",
            LastNameEn = "Branch",
            Status = "Active",
        };

        var athleteRepo = CreateRepoStub([activeAthlete, deletedAthlete, foreignBranchAthlete]);
        var seasonRepo = CreateRepoStub<AcademySeason>([]);
        var programRepo = CreateRepoStub<AcademyProgram>([]);
        var offeringRepo = CreateRepoStub<ProgramOffering>([]);
        var trialRepo = CreateRepoStub<AcademyTrial>([]);
        var enrollmentRepo = CreateRepoStub<AcademyEnrollment>([]);
        var groupRepo = CreateRepoStub<TrainingGroup>([]);
        var sessionRepo = CreateRepoStub<TrainingSession>([]);
        var locationRepo = CreateRepoStub<ExternalLocation>([]);

        var user = CreateBasicUser(
            tenantId,
            permissions: ["academy-athletes.view", "academy-safeguarding.view"]
        );
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                allowedBranch,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                deniedBranch,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns([allowedBranch]);

        var existence = new AcademyEntityExistenceChecker(
            seasonRepo,
            programRepo,
            offeringRepo,
            athleteRepo,
            trialRepo,
            enrollmentRepo,
            groupRepo,
            sessionRepo,
            locationRepo,
            user,
            scopeResolver
        );

        (await existence.ExistsAsync("academy.athlete", activeAthlete.Id, null)).Should().BeTrue();
        (await existence.ExistsAsync("academy.athlete", deletedAthlete.Id, null))
            .Should()
            .BeFalse();
        (await existence.ExistsAsync("academy.athlete", foreignBranchAthlete.Id, null))
            .Should()
            .BeFalse();

        var fls = CreateEmptyFlsResolver();
        var lookup = new AcademyEntityLookupProvider(
            seasonRepo,
            programRepo,
            offeringRepo,
            athleteRepo,
            trialRepo,
            enrollmentRepo,
            groupRepo,
            sessionRepo,
            locationRepo,
            scopeResolver,
            fls
        );
        lookup.EnforcesScopeInSearchQuery.Should().BeTrue();
        lookup.EnforcesFieldVisibilityForResolution.Should().BeTrue();

        var scope = EntityLookupScope.ForTenants([tenantId]);
        var guidSearch = await lookup.SearchAsync(
            new EntityLookupRequest("academy.athlete", activeAthlete.Id.ToString(), 1, 20),
            scope,
            CancellationToken.None
        );
        guidSearch.Items.Should().BeEmpty();

        var nameSearch = await lookup.SearchAsync(
            new EntityLookupRequest("academy.athlete", "Youssef", 1, 20),
            scope,
            CancellationToken.None
        );
        var lookupRow = Assert.Single(nameSearch.Items);
        lookupRow.Item.Id.Should().Be(activeAthlete.Id);
        lookupRow.Item.Secondary.Should().Be("ATH-00010");

        var duplicateService = new AcademyIntakeDuplicateService(
            athleteRepo,
            user,
            scopeResolver,
            fls,
            CreatePrefixIdEncryption()
        );
        var dupResult = await duplicateService.FindCandidatesAsync(
            new AcademyDuplicateCheckRequest(
                FullName: "Youssef",
                Email: null,
                Phone: "+966501112233",
                PhoneRegionCode: "SA"
            )
        );
        dupResult.IsSuccess.Should().BeTrue();
        var match = Assert.Single(dupResult.Value);
        match.EncryptedAthleteId.Should().StartWith("enc:");
        match.MatchKind.Should().Be(ContactDuplicateMatchKind.ExactContact);
    }

    private static AcademyFeesReceivableDataExchangeProvider CreateFeesProvider(
        Guid tenantId,
        out AcademyEnrollment enrollment,
        out AcademyAthlete athlete,
        out ProgramOffering offering,
        out AcademyProgram program
    )
    {
        var branchId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();

        program = new AcademyProgram
        {
            Id = programId,
            TenantId = tenantId,
            NameEn = "Elite Football",
            NameAr = "كرة قدم",
            Code = "FB-01",
        };
        offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            ProgramId = programId,
            BranchId = branchId,
            NameEn = "Autumn U14",
            NameAr = "خريف",
        };
        athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            PrimaryBranchId = branchId,
            FirstNameEn = "=CMD('calc')",
            LastNameEn = "Formula",
            FirstNameAr = "سعيد",
            LastNameAr = "علي",
            MembershipNumber = "ATH-00001",
        };
        enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            EnrollmentDate = new DateOnly(2026, 10, 1),
            PriceAmount = 500m,
            PriceCurrency = "SAR",
            FinanceInvoiceReference = "INV-1001",
            Notes = "Internal private billing note",
        };

        var finance = Substitute.For<IFinanceContract>();
        finance
            .GetReceivablesBySourceReferencesAsync(
                tenantId,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>([
                    new FinanceReceivableDetailsDto(
                        Guid.NewGuid(),
                        "INV-1001",
                        "PartiallyPaid",
                        500m,
                        0m,
                        150m,
                        350m,
                        "SAR",
                        Guid.NewGuid(),
                        Guid.NewGuid(),
                        "Academy",
                        "academy-enrollment:" + enrollmentId.ToString("N"),
                        DateTime.UtcNow.AddDays(-5),
                        DateTime.UtcNow.AddDays(10),
                        false,
                        0,
                        DateTime.UtcNow,
                        []
                    ),
                ])
            );

        return new AcademyFeesReceivableDataExchangeProvider(
            CreateRepoStub([enrollment]),
            CreateRepoStub([athlete]),
            CreateRepoStub([offering]),
            CreateRepoStub([program]),
            finance,
            CreateAllowAllBranchScopeResolver(),
            CreatePrefixIdEncryption(),
            CreateEmptyFlsResolver()
        );
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        InMemoryBlobStorageStub Blobs
    ) BuildOrchestrator(
        Guid tenantId,
        IEnumerable<IEntityDataExchangeProvider> providers,
        bool isSystemProtectedUser = false
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var currentUser = CreateBasicUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "academy-enrollments.view",
            ],
            isSystemProtectedUser: isSystemProtectedUser
        );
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

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var blobs = new InMemoryBlobStorageStub();
        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobs,
            currentUser,
            featureChecker,
            quotaCounter,
            CreateEmptyFlsResolver(),
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance
        );
        return (orchestrator, db, blobs);
    }

    private static IAcademyRepository<TEntity> CreateRepoStub<TEntity>(List<TEntity> items)
        where TEntity : Entity<Guid>
    {
        var repo = Substitute.For<IAcademyRepository<TEntity>>();
        repo.AsNoTracking().Returns(_ => items.AsQueryable());
        repo.AsNoTrackingIgnoreFilters().Returns(_ => items.AsQueryable());
        repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => items.FirstOrDefault(x => x.Id == ci.ArgAt<Guid>(0)));
        repo.FindAsync(Arg.Any<Expression<Func<TEntity, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                items.Where(ci.ArgAt<Expression<Func<TEntity, bool>>>(0).Compile()).ToList()
            );
        repo.CountAsync(Arg.Any<Expression<Func<TEntity, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(ci => items.Count(ci.ArgAt<Expression<Func<TEntity, bool>>>(0).Compile()));
        return repo;
    }

    private static IOperationalScopeAccessResolver CreateAllowAllBranchScopeResolver()
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.ArgAt<IReadOnlyCollection<Guid>>(1).ToList());
        return resolver;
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

    private static IRestrictedFieldsResolver CreateEmptyFlsResolver()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static ICurrentUser CreateBasicUser(
        Guid tenantId,
        IReadOnlyCollection<string> permissions,
        bool isSystemProtectedUser = false
    )
    {
        var permSet = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSystemProtectedUser.Returns(isSystemProtectedUser);
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Permissions.Returns(permSet);
        user.HasPermission(Arg.Any<string>())
            .Returns(ci => isSystemProtectedUser || permSet.Contains(ci.ArgAt<string>(0)));
        user.CanAccessTenant(Arg.Any<Guid?>())
            .Returns(ci => isSystemProtectedUser || ci.ArgAt<Guid?>(0) == tenantId);
        return user;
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

    private sealed class InMemoryBlobStorageStub : IBlobStorage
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
        ) =>
            Task.FromResult<Stream?>(
                _store.TryGetValue((container, fileName), out var bytes)
                    ? new MemoryStream(bytes, writable: false)
                    : null
            );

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
