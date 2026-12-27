using System.Collections.Concurrent;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Storage;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Commands;
using DataTransfer.Application.Configuration;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Unit tests verifying Slice 2 Reporting &amp; Document Generation invariants:
/// <see cref="DocumentBrandContextResolver"/> feature gates, blob-first internal logo resolution,
/// WCAG contrast enforcement, per-tenant caching, strict non-leaking white-label fallback,
/// <see cref="TransactionalDocumentOrchestrator"/> zero-job/re-entrancy behavior,
/// and <see cref="ReportOrchestrator"/> normal-RLS dataset execution, sync/async threshold spill,
/// queued worker revalidation, and download scope/expiry enforcement.
/// </summary>
public sealed class ReportingAndBrandingOrchestrationTests
{
    [Fact]
    public async Task BrandContextResolver_WhenFeaturesDisabled_ReturnsScripeDefaultWithFooterMark()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Al-Ahly Sporting Club",
                    "AHLY",
                    LogoUrl: "/api/files/tenant-logos/logo.png",
                    PrimaryColor: "#C8102E",
                    SecondaryColor: "#FFD700",
                    CompanyName: "Al-Ahly SC"
                )
            );

        var resolver = new DocumentBrandContextResolver(
            featureChecker,
            NullLogger<DocumentBrandContextResolver>.Instance,
            tenantResolver,
            cache: new MemoryCache(new MemoryCacheOptions { SizeLimit = 64 })
        );

        var ctx = await resolver.ResolveAsync(tenantId, "ar");

        ctx.Mode.Should().Be(DocumentBrandingMode.ScripeDefault);
        ctx.ShowScripeFooterMark.Should().BeTrue();
        ctx.LogoBytes.Should().BeNull();
        ctx.IsRtl.Should().BeTrue();
        ctx.PrimaryHex.Should().Be(NexusDocumentPalette.VoidHex);
        ctx.AccentHex.Should().Be(NexusDocumentPalette.SignalLimeHex);
    }

    [Fact]
    public async Task BrandContextResolver_WhenLogoEnabledOnly_ResolvesBlobFirstLogoAndCoBrandedMode()
    {
        var tenantId = Guid.NewGuid();
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        var blobStorage = new InMemoryBlobStorage();
        await blobStorage.UploadAsync(
            "tenant-logo",
            $"{tenantId:N}_logo.png",
            new MemoryStream(pngHeader),
            "image/png"
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Logo.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Branding.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Zamalek SC",
                    "ZSC",
                    LogoUrl: $"/api/files/tenant-logos/{tenantId:N}_logo.png",
                    CompanyName: "Zamalek Sporting Club"
                )
            );

        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 64 });
        var resolver = new DocumentBrandContextResolver(
            featureChecker,
            NullLogger<DocumentBrandContextResolver>.Instance,
            tenantResolver,
            blobStorage,
            cache: cache
        );

        var first = await resolver.ResolveAsync(tenantId, "en");
        var second = await resolver.ResolveAsync(tenantId, "en");

        first.Mode.Should().Be(DocumentBrandingMode.CoBranded);
        first.ShowScripeFooterMark.Should().BeTrue();
        first.LogoBytes.Should().Equal(pngHeader);
        first.LogoMimeType.Should().Be("image/png");
        first.CompanyDisplayName.Should().Be("Zamalek Sporting Club");
        second.LogoBytes.Should().Equal(pngHeader);

        // Second resolve hits IMemoryCache so ITenantInfoResolver is queried once.
        await tenantResolver.Received(1).GetByIdAsync(tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BrandContextResolver_WhenWhiteLabelAndLogoMissingOrCorrupt_FallsBackWithZeroScripeLeakAndWcagContrast()
    {
        var tenantId = Guid.NewGuid();
        var blobStorage = new InMemoryBlobStorage();
        // Corrupt non-image bytes stored at logo key
        await blobStorage.UploadAsync(
            "tenant-logo",
            $"{tenantId:N}_logo.png",
            new MemoryStream("not-an-image-payload"u8.ToArray()),
            "image/png"
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Logo.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Branding.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Pyramids FC",
                    "PFC",
                    LogoUrl: $"/api/files/tenant-logos/{tenantId:N}_logo.png",
                    PrimaryColor: "#0F3D5E",
                    SecondaryColor: "#E8FF7A", // Very bright yellow-lime -> must be darkened for >=4.5:1 on light ground
                    CompanyName: "Pyramids Football Club"
                )
            );

        var resolver = new DocumentBrandContextResolver(
            featureChecker,
            NullLogger<DocumentBrandContextResolver>.Instance,
            tenantResolver,
            blobStorage,
            cache: new MemoryCache(new MemoryCacheOptions { SizeLimit = 64 })
        );

        var ctx = await resolver.ResolveAsync(tenantId, "en");

        ctx.Mode.Should().Be(DocumentBrandingMode.TenantWhiteLabel);
        ctx.ShowScripeFooterMark.Should().BeFalse();
        ctx.LogoBytes.Should().BeNull("corrupt image bytes must fall back cleanly to monogram");
        ctx.FooterText.Should().Be("Pyramids Football Club");
        ctx.FooterText.Should().NotContain("SCRIPE");
        ctx.PrimaryHex.Should().Be("#0F3D5E");
        ctx.LightAccentTextHex.Should().NotBe("#E8FF7A");
    }

    [Fact]
    public async Task BrandContextResolver_RejectsArbitraryExternalLogoUrlsWithoutHttpFetch()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Logo.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Branding.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Wadi Degla",
                    "WDG",
                    LogoUrl: "https://169.254.169.254/latest/meta-data/iam.png",
                    CompanyName: "Wadi Degla SC"
                )
            );

        var resolver = new DocumentBrandContextResolver(
            featureChecker,
            NullLogger<DocumentBrandContextResolver>.Instance,
            tenantResolver,
            blobStorage: new InMemoryBlobStorage()
        );

        var ctx = await resolver.ResolveAsync(tenantId, "en");

        ctx.Mode.Should().Be(DocumentBrandingMode.TenantWhiteLabel);
        ctx.LogoBytes.Should().BeNull();
        ctx.ShowScripeFooterMark.Should().BeFalse();
    }

    [Fact]
    public async Task TransactionalDocumentOrchestrator_GeneratesSynchronouslyWithoutJobsAndBlocksRecursion()
    {
        var tenantId = Guid.NewGuid();
        var user = new ReportTestCurrentUser(tenantId, ["finance.invoices.view"]);
        var brandResolver = Substitute.For<IDocumentBrandContextResolver>();
        brandResolver
            .ResolveAsync(tenantId, "en", true, Arg.Any<CancellationToken>())
            .Returns(DocumentBrandContext.CreateScripeDefault("en", "Al-Ahly SC"));

        var renderEngine = Substitute.For<IDocumentRenderEngine>();
        var audit = Substitute.For<IAuditService>();
        TransactionalDocumentOrchestrator? orchestrator = null;

        renderEngine
            .RenderTransactionalDocumentAsync(
                Arg.Any<TransactionalDocumentModel>(),
                Arg.Any<DocumentBrandContext>(),
                Core.Application.Documents.DocumentFormat.Pdf,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new GeneratedDocumentFile(
                    "%PDF-1.4\n"u8.ToArray(),
                    "application/pdf",
                    "inv-001.pdf"
                )
            );

        orchestrator = new TransactionalDocumentOrchestrator(
            brandResolver,
            renderEngine,
            audit,
            user,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );

        var model = new TransactionalDocumentModel(
            TransactionalDocumentKind.Invoice,
            "INV-2026-001",
            "Subscription Invoice",
            "EGP",
            DateTime.UtcNow,
            new TransactionalContactBlock("Al-Ahly SC"),
            new TransactionalContactBlock("Athlete #1"),
            [new TransactionalLineItem("Monthly Training", 1, 1500m, 1500m)],
            1500m,
            1500m
        );

        var res = await orchestrator.GenerateTransactionalDocumentAsync(
            new TransactionalDocumentRequest(
                tenantId,
                "en",
                model,
                FileNameOverride: "../custom-inv.pdf"
            )
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.FileName.Should().Be("custom-inv.pdf");
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                "TRANSACTIONAL_DOCUMENT_GENERATED",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        // Verify AsyncLocal<bool> re-entrancy protection blocks recursive generation inside render engine.
        var recursiveRenderEngine = Substitute.For<IDocumentRenderEngine>();
        var recursiveOrchestrator = new TransactionalDocumentOrchestrator(
            brandResolver,
            recursiveRenderEngine,
            audit,
            user,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );
        Result<GeneratedDocumentFile>? nestedResult = null;
        recursiveRenderEngine
            .RenderTransactionalDocumentAsync(
                Arg.Any<TransactionalDocumentModel>(),
                Arg.Any<DocumentBrandContext>(),
                Core.Application.Documents.DocumentFormat.Pdf,
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                nestedResult = await recursiveOrchestrator.GenerateTransactionalDocumentAsync(
                    new TransactionalDocumentRequest(tenantId, "en", model)
                );
                return new GeneratedDocumentFile([1, 2, 3], "application/pdf", "inv.pdf");
            });

        await recursiveOrchestrator.GenerateTransactionalDocumentAsync(
            new TransactionalDocumentRequest(tenantId, "en", model)
        );

        nestedResult.Should().NotBeNull();
        nestedResult!.IsFailure.Should().BeTrue();
        nestedResult.Error.Code.Should().Be("DataTransfer.ReentrancyBlocked");
    }

    [Fact]
    public async Task ReportOrchestrator_ExecutesProviderUnderNormalTenantRls_AndSpillsAboveThresholdWithGatedDownload()
    {
        var tenantId = Guid.NewGuid();
        var user = new ReportTestCurrentUser(
            tenantId,
            ["datatransfer.jobs.view", "datatransfer.jobs.manage", "finance.reports.view"]
        );
        await using var db = CreateDb(user);
        var blobStorage = new InMemoryBlobStorage();
        var artifactStorage = new ArtifactStorageService(blobStorage);

        RlsElevationReason? observedRlsDuringProvider = RlsElevationReason.DataExchange;
        var rowCountToEmit = 2;

        var provider = new StubReportProvider(
            new ReportDescriptor(
                "finance.revenue-summary",
                "Finance",
                "Revenue Summary",
                "ملخص الإيرادات",
                "Summary",
                "ملخص",
                DocumentArtifactClass.ExecutiveReport,
                "Finance.Enabled",
                "finance.reports.view",
                [
                    Core.Application.Documents.DocumentFormat.Pdf,
                    Core.Application.Documents.DocumentFormat.Xlsx,
                ]
            ),
            buildDataset: ctx =>
            {
                // Verify normal tenant DB-RLS (NO DataExchange or BackgroundJob elevation active!)
                observedRlsDuringProvider = RlsElevationScope.AmbientReason;
                var rows = Enumerable
                    .Range(1, rowCountToEmit)
                    .Select(i =>
                        (IReadOnlyDictionary<string, string?>)
                            new Dictionary<string, string?> { ["Invoice"] = $"INV-{i}" }
                    )
                    .ToList();
                return Result.Success(
                    new ReportDocumentModel(
                        "finance.revenue-summary",
                        DocumentArtifactClass.ExecutiveReport,
                        "Revenue Summary",
                        DateTime.UtcNow,
                        ScopeBadgeLabel: ctx.ScopeSummaryEn,
                        Sections:
                        [
                            new ReportTableSection(
                                "Invoices",
                                [new ReportColumnSpec("Invoice", "Invoice", "الفاتورة")],
                                rows
                            ),
                        ]
                    )
                );
            }
        );

        var brandResolver = Substitute.For<IDocumentBrandContextResolver>();
        brandResolver
            .ResolveAsync(tenantId, "en", true, Arg.Any<CancellationToken>())
            .Returns(DocumentBrandContext.CreateScripeDefault("en", "Al-Ahly SC"));

        var renderEngine = Substitute.For<IDocumentRenderEngine>();
        renderEngine
            .RenderReportAsync(
                Arg.Any<ReportDocumentModel>(),
                Arg.Any<DocumentBrandContext>(),
                Arg.Any<Core.Application.Documents.DocumentFormat>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new GeneratedDocumentFile(
                    "%PDF-1.4\nreport"u8.ToArray(),
                    "application/pdf",
                    "rev.pdf"
                )
            );

        var wakeup = Substitute.For<IDataTransferJobWakeupSignal>();
        var orchestrator = CreateReportOrchestrator(
            db,
            [provider],
            brandResolver,
            renderEngine,
            artifactStorage,
            user,
            new DataTransferOptions { SyncReportMaxRows = 5 },
            wakeup
        );

        // 1. Verify GenerateReportCommand non-cacheable invariant
        var cmd = new GenerateReportCommand(
            new GenerateReportRequestDto("finance.revenue-summary")
        );
        ((IIdempotentCommand)cmd).IsResponseCacheable.Should().BeFalse();

        // 2. Sync execution (2 <= 5) even when ambient RLS elevation was active around worker/caller
        using (RlsElevationScope.BeginAmbient(RlsElevationReason.BackgroundJob, "test-ambient"))
        {
            var syncRes = await orchestrator.GenerateReportAsync(
                new GenerateReportRequestDto(
                    "finance.revenue-summary",
                    Core.Application.Documents.DocumentFormat.Pdf
                )
            );
            syncRes.IsSuccess.Should().BeTrue();
            syncRes.Value.ExecutedSynchronously.Should().BeTrue();
            syncRes.Value.File.Should().NotBeNull();
            observedRlsDuringProvider
                .Should()
                .Be(RlsElevationReason.None, "provider must execute under normal tenant DB-RLS");
        }

        // 3. Above-threshold execution (10 > 5) spills to async DataTransferJob under RLS ledger elevation
        rowCountToEmit = 10;
        var asyncRes = await orchestrator.GenerateReportAsync(
            new GenerateReportRequestDto(
                "finance.revenue-summary",
                Core.Application.Documents.DocumentFormat.Pdf
            )
        );
        asyncRes.IsSuccess.Should().BeTrue();
        asyncRes.Value.ExecutedSynchronously.Should().BeFalse();
        asyncRes.Value.QueuedJob.Should().NotBeNull();
        asyncRes.Value.QueuedJob!.ImportMode.Should().Be("Report");
        wakeup.Received(1).Signal(asyncRes.Value.QueuedJob.Id, tenantId);

        // 4. Process queued job via IReportJobRunner
        observedRlsDuringProvider = RlsElevationReason.DataExchange;
        var processed = await orchestrator.ProcessSingleReportJobAsync(asyncRes.Value.QueuedJob.Id);
        processed.Should().BeTrue();
        observedRlsDuringProvider
            .Should()
            .Be(
                RlsElevationReason.None,
                "background report provider must still run under normal tenant DB-RLS"
            );

        // 5. Same creator downloads report artifact cleanly
        var download = await orchestrator.DownloadReportJobAsync(asyncRes.Value.QueuedJob.Id);
        download.IsSuccess.Should().BeTrue();
        download.Value.ContentType.Should().Be("application/pdf");

        // 6. Narrower-scope ("Own") colleague is blocked from downloading creator's report
        var narrowerUser = new ReportTestCurrentUser(
            tenantId,
            ["datatransfer.jobs.view", "finance.reports.view"],
            permissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["finance.reports.view"] = "own",
            }
        );
        var narrowerOrchestrator = CreateReportOrchestrator(
            db,
            [provider],
            brandResolver,
            renderEngine,
            artifactStorage,
            narrowerUser,
            new DataTransferOptions { SyncReportMaxRows = 5 },
            wakeup
        );
        var denied = await narrowerOrchestrator.DownloadReportJobAsync(asyncRes.Value.QueuedJob.Id);
        denied.IsFailure.Should().BeTrue();
        denied.Error.Code.Should().Be("DataTransfer.Forbidden");
    }

    [Fact]
    public async Task GenerateReportDocumentAsync_SupportsPlatformEmptyTenantAndTenantScopedRenderingWithoutJobs()
    {
        var brandResolver = Substitute.For<IDocumentBrandContextResolver>();
        brandResolver
            .ResolveAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => DocumentBrandContext.CreateScripeDefault(ci.ArgAt<string?>(1) ?? "en"));

        var renderEngine = Substitute.For<IDocumentRenderEngine>();
        renderEngine
            .RenderReportAsync(
                Arg.Any<ReportDocumentModel>(),
                Arg.Any<DocumentBrandContext>(),
                Arg.Any<Core.Application.Documents.DocumentFormat>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new GeneratedDocumentFile(
                    [1, 2, 3],
                    "application/pdf",
                    "entitlements-subscriptions_20261211.pdf"
                )
            );

        var currentUser = new ReportTestCurrentUser(Guid.Empty, ["subscriptions.view"]);
        var sut = new TransactionalDocumentOrchestrator(
            brandResolver,
            renderEngine,
            Substitute.For<IAuditService>(),
            currentUser,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );

        var model = new ReportDocumentModel(
            ReportKey: "entitlements.subscriptions",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: "Subscriptions Report",
            GeneratedAtUtc: DateTime.UtcNow
        );

        var result = await sut.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: Guid.Empty,
                Locale: "en",
                Model: model,
                Format: Core.Application.Documents.DocumentFormat.Pdf,
                FileNameOverride: "../evil/subscriptions-export.pdf"
            )
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FileName.Should().Be("subscriptions-export.pdf");
        await brandResolver
            .Received(1)
            .ResolveAsync(Guid.Empty, "en", true, Arg.Any<CancellationToken>());
    }

    private static PostgreSqlDataTransferDbContext CreateDb(ICurrentUser user)
    {
        var opts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase($"dt-slice2-{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new PostgreSqlDataTransferDbContext(
            opts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            user
        );
    }

    private static ReportOrchestrator CreateReportOrchestrator(
        DataTransferDbContext db,
        IEnumerable<IReportDatasetProvider> providers,
        IDocumentBrandContextResolver brandResolver,
        IDocumentRenderEngine renderEngine,
        IArtifactStorageService artifactStorage,
        ReportTestCurrentUser user,
        DataTransferOptions options,
        IDataTransferJobWakeupSignal wakeup
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var userInfo = Substitute.For<IUserInfoResolver>();
        userInfo.IsActiveUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        var revCache = Substitute.For<IAccountRevocationCache>();
        revCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new TenantBasicInfo(ci.ArgAt<Guid>(0), "Test", "TST", IsActive: true));

        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(user.Permissions, StringComparer.OrdinalIgnoreCase));

        return new ReportOrchestrator(
            db,
            providers,
            brandResolver,
            renderEngine,
            artifactStorage,
            user,
            featureChecker,
            Substitute.For<IAuditService>(),
            NullLogger<ReportOrchestrator>.Instance,
            Options.Create(options),
            wakeupSignal: wakeup,
            userInfoResolver: userInfo,
            userPermissionCache: permCache,
            tenantInfoResolver: tenantResolver,
            accountRevocationCache: revCache
        );
    }

    private sealed class StubReportProvider(
        ReportDescriptor descriptor,
        Func<ReportExecutionContext, Result<ReportDocumentModel>> buildDataset
    ) : IReportDatasetProvider
    {
        public ReportDescriptor Descriptor => descriptor;

        public Task<Result<ReportDocumentModel>> BuildDatasetAsync(
            ReportExecutionContext context,
            CancellationToken ct = default
        ) => Task.FromResult(buildDataset(context));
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

    private sealed class ReportTestCurrentUser(
        Guid tenantId,
        IEnumerable<string> perms,
        IReadOnlyDictionary<string, string>? permissionScopes = null
    ) : ICurrentUser
    {
        private readonly HashSet<string> _perms = perms.ToHashSet(StringComparer.OrdinalIgnoreCase);

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "report-tester";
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
            permissionScopes ?? new Dictionary<string, string>();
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
