using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using CRM.Application.DTOs.Reports;
using CRM.Application.Queries.Reports;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Reporting;
using CRM.Infrastructure.Services;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CRM.Application.Tests.Reporting;

public sealed class CrmCommercialReportDatasetProviderTests
{
    private const string BrainBaseRoot = @"C:\Users\seifmoustafa\.gemini\antigravity\brain";
    private const string EvidenceBrainRoot =
        @"C:\Users\seifmoustafa\.gemini\antigravity\brain\ab1821f0-ed06-4b0e-9f93-76faec10ddc8";

    private sealed class TestCrmDbContext(
        DbContextOptions<TestCrmDbContext> options,
        ICurrentUser? currentUser = null
    ) : CRMDbContext(options, new DatabaseOptions(), currentUser);

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _repUserId = Guid.NewGuid();
    private readonly Guid _peerUserId = Guid.NewGuid();
    private readonly Guid _managerUserId = Guid.NewGuid();

    private static ICurrentUser CreateActor(
        Guid tenantId,
        Guid userId,
        IReadOnlyList<BoundGrant>? grants = null,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Username.Returns("tariq.mansoor@scripe.test");
        user.BoundGrants.Returns(grants ?? Array.Empty<BoundGrant>());
        user.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    private static BoundGrant MakeGrant(string action, Guid tenantId, RecordScopeKind scope) =>
        new(
            action,
            TenantBinding.Exact(tenantId),
            scope,
            OrgConstraintSet.Unrestricted,
            ResourceConstraintSet.Unrestricted,
            new GrantProvenance(
                GrantSourceKind.RolePermission,
                Guid.NewGuid(),
                "CRM Role",
                tenantId
            )
        );

    private static TestCrmDbContext CreateDbContext(ICurrentUser actor)
    {
        var options = new DbContextOptionsBuilder<TestCrmDbContext>()
            .UseInMemoryDatabase($"crm-report-provider-{Guid.NewGuid():N}")
            .Options;
        return new TestCrmDbContext(options, actor);
    }

    private static (
        CrmPipeline StandardPipeline,
        CrmPipeline RestrictedPipeline,
        CrmPipelineStage DiscoveryStage,
        CrmPipelineStage ProposalStage
    ) SeedCommercialPortfolio(TestCrmDbContext db, Guid tenantId, Guid repId, Guid peerId)
    {
        var stdPipeId = Guid.NewGuid();
        var restrictedPipeId = Guid.NewGuid();

        var discovery = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = stdPipeId,
            StageKey = DefaultStageKeys.Discovery,
            SortOrder = 1,
            LabelEn = "Discovery",
            LabelAr = "استكشاف",
            ProbabilityPercent = 20,
        };
        var proposal = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = stdPipeId,
            StageKey = DefaultStageKeys.Proposal,
            SortOrder = 4,
            LabelEn = "Proposal",
            LabelAr = "عرض تجاري",
            ProbabilityPercent = 60,
        };

        var stdPipeline = new CrmPipeline
        {
            Id = stdPipeId,
            TenantId = tenantId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "المسار التجاري القياسي",
            EntityType = "deal",
            IsDefault = true,
            AccessMode = CrmPipelineAccessMode.Standard,
            Stages = [discovery, proposal],
        };

        var restrictedStage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = restrictedPipeId,
            StageKey = DefaultStageKeys.Negotiation,
            SortOrder = 5,
            LabelEn = "Executive Negotiation",
            LabelAr = "تفاوض تنفيذي",
            ProbabilityPercent = 85,
        };

        var restrictedPipeline = new CrmPipeline
        {
            Id = restrictedPipeId,
            TenantId = tenantId,
            Key = "vip-sponsorship",
            NameEn = "Restricted VIP Sponsorships",
            NameAr = "رعايات كبار الشخصيات المقيدة",
            EntityType = "deal",
            IsDefault = false,
            AccessMode = CrmPipelineAccessMode.Restricted,
            Stages = [restrictedStage],
        };

        db.Pipelines.AddRange(stdPipeline, restrictedPipeline);

        var now = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        db.Opportunities.AddRange(
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Al-Ahly Academy Expansion",
                PipelineId = stdPipeId,
                StageId = proposal.Id,
                StageKey = proposal.StageKey,
                StageLabelEnSnapshot = proposal.LabelEn,
                StageLabelArSnapshot = proposal.LabelAr,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 1_200_000m,
                CurrencyCode = "SAR",
                OwnerUserId = repId,
                CreatedAt = now.AddDays(-20),
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Gulf Broadcast Rights",
                PipelineId = stdPipeId,
                StageId = discovery.Id,
                StageKey = discovery.StageKey,
                StageLabelEnSnapshot = discovery.LabelEn,
                StageLabelArSnapshot = discovery.LabelAr,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 400_000m,
                CurrencyCode = "USD",
                OwnerUserId = repId,
                CreatedAt = now.AddDays(-12),
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Peer Rep Stadium Deal",
                PipelineId = stdPipeId,
                StageId = proposal.Id,
                StageKey = proposal.StageKey,
                StageLabelEnSnapshot = proposal.LabelEn,
                StageLabelArSnapshot = proposal.LabelAr,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 500_000m,
                CurrencyCode = "SAR",
                OwnerUserId = peerId,
                CreatedAt = now.AddDays(-10),
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Closed Won Kit Sponsorship",
                PipelineId = stdPipeId,
                StageId = proposal.Id,
                StageKey = proposal.StageKey,
                StageLabelEnSnapshot = proposal.LabelEn,
                StageLabelArSnapshot = proposal.LabelAr,
                Status = OpportunityStatus.Won,
                EstimatedAmount = 800_000m,
                CurrencyCode = "SAR",
                OwnerUserId = repId,
                CreatedAt = now.AddDays(-30),
                ClosedAtUtc = now.AddDays(-12),
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Restricted Sovereign Naming Deal",
                PipelineId = restrictedPipeId,
                StageId = restrictedStage.Id,
                StageKey = restrictedStage.StageKey,
                StageLabelEnSnapshot = restrictedStage.LabelEn,
                StageLabelArSnapshot = restrictedStage.LabelAr,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 900_000m,
                CurrencyCode = "SAR",
                OwnerUserId = repId,
                CreatedAt = now.AddDays(-5),
            }
        );

        db.Leads.AddRange(
            new CrmLead
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Rep Lead Qualified",
                Status = LeadStatus.Qualified,
                OwnerUserId = repId,
            },
            new CrmLead
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Rep Lead Converted",
                Status = LeadStatus.Converted,
                OwnerUserId = repId,
            },
            new CrmLead
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Title = "Peer Lead New",
                Status = LeadStatus.New,
                OwnerUserId = peerId,
            }
        );

        db.SaveChanges();
        return (stdPipeline, restrictedPipeline, discovery, proposal);
    }

    private static ISender CreateQuerySender(
        TestCrmDbContext db,
        ICurrentUser actor,
        bool maskEstimatedAmount = false
    )
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(
                    maskEstimatedAmount
                        ? new HashSet<string>(["estimatedAmount"], StringComparer.OrdinalIgnoreCase)
                        : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            );

        var visibilityPolicy = new CrmRecordVisibilityPolicy(db, actor);
        var handler = new GetPipelineReportQueryHandler(
            new CrmOpportunityRepository(db),
            new CrmLeadRepository(db),
            new CrmPipelineRepository(db),
            visibilityPolicy,
            actor,
            fls,
            new CrmSalesActivityRepository(db)
        );

        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetPipelineReportQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                handler.Handle(ci.Arg<GetPipelineReportQuery>(), ci.Arg<CancellationToken>())
            );
        return sender;
    }

    [Fact]
    public void DependencyInjection_AddCRMModule_RegistersCrmCommercialReportDatasetProvider()
    {
        var services = new ServiceCollection();
        services.AddCRMModule(new ConfigurationBuilder().Build());

        var descriptor = services.FirstOrDefault(sd =>
            sd.ServiceType == typeof(IReportDatasetProvider)
            && sd.ImplementationType == typeof(CrmCommercialReportDatasetProvider)
        );

        descriptor.Should().NotBeNull();
        descriptor!.Lifetime.Should().Be(ServiceLifetime.Scoped);

        var provider = new CrmCommercialReportDatasetProvider(
            Substitute.For<ISender>(),
            CreateActor(_tenantId, _managerUserId)
        );
        provider.Descriptor.ReportKey.Should().Be("crm.commercial-pipeline");
        provider.Descriptor.OwningModule.Should().Be("CRM");
        provider.Descriptor.RequiredFeature.Should().Be("CRM.Enabled");
        provider.Descriptor.RequiredPermission.Should().Be("crm.reports.export");
        provider.Descriptor.SupportedFormats.Should().Contain(CoreDocumentFormat.Pdf);
        provider.Descriptor.SupportedFormats.Should().Contain(CoreDocumentFormat.Xlsx);
        provider.Descriptor.SupportedFormats.Should().Contain(CoreDocumentFormat.Csv);
    }

    [Fact]
    public async Task BuildDatasetAsync_MultiCurrencyIsolation_AndFilterForwarding()
    {
        var manager = CreateActor(
            _tenantId,
            _managerUserId,
            [
                MakeGrant("crm.reports.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.TenantAll),
            ],
            "crm.reports.read",
            "crm.reports.export",
            "crm.opportunities.read",
            "crm.leads.read"
        );
        await using var db = CreateDbContext(manager);
        var (stdPipe, _, _, _) = SeedCommercialPortfolio(db, _tenantId, _repUserId, _peerUserId);

        var provider = new CrmCommercialReportDatasetProvider(
            CreateQuerySender(db, manager),
            manager
        );

        // 1. No currency filter -> strict multi-currency isolation (SAR & USD separate rows)
        var isolatedRes = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantId: _tenantId,
                ActorUserId: _managerUserId,
                Locale: "en",
                RequestedFormat: CoreDocumentFormat.Xlsx,
                ScopeSummaryEn: "All Tenant Records"
            )
        );

        isolatedRes.IsSuccess.Should().BeTrue();
        var isolated = isolatedRes.Value;
        isolated.Sections.Should().HaveCount(3);
        var currencyRows = isolated.Sections![0].Rows;
        currencyRows.Should().HaveCount(2);
        currencyRows.Select(r => r["currency"]).Should().Contain("SAR");
        currencyRows.Select(r => r["currency"]).Should().Contain("USD");
        currencyRows.First(r => r["currency"] == "SAR")["openAmount"].Should().Be("1700000.00");
        currencyRows.First(r => r["currency"] == "USD")["openAmount"].Should().Be("400000.00");

        // 2. Explicit currency + pipelineId + ownerId + dateFrom/dateTo filters forwarded
        var fxRes = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantId: _tenantId,
                ActorUserId: _managerUserId,
                Locale: "en",
                Search: "Academy",
                Filters: new Dictionary<string, string>
                {
                    ["currency"] = "usd",
                    ["pipelineId"] = stdPipe.Id.ToString(),
                    ["ownerId"] = _repUserId.ToString(),
                    ["dateFrom"] = "2026-11-01",
                    ["dateTo"] = "2026-12-11",
                },
                RequestedFormat: CoreDocumentFormat.Pdf
            )
        );

        fxRes.IsSuccess.Should().BeTrue();
        var fxDoc = fxRes.Value;
        fxDoc.Sections![0].Rows.Should().HaveCount(1);
        fxDoc.Sections[0].Rows[0]["currency"].Should().Be("USD");
        fxDoc.PeriodFromUtc.Should().Be(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        fxDoc.PeriodToUtc.Should().Be(new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc));
        fxDoc.AppliedFilters.Should().NotBeNull();
        var filterKeys = fxDoc.AppliedFilters!.Select(f => f.Key).ToList();
        filterKeys.Should().Contain("Currency");
        filterKeys.Should().Contain("Pipeline");
        filterKeys.Should().Contain("Owner");
        filterKeys.Should().Contain("Search");
        fxDoc.Footnotes.Should().Contain(n => n.Contains("USD", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BuildDatasetAsync_EnforcesBoundGrants_OwnScope_AndRestrictedPipelineAcl()
    {
        var rep = CreateActor(
            _tenantId,
            _repUserId,
            [
                MakeGrant("crm.reports.read", _tenantId, RecordScopeKind.Own),
                MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.Own),
                MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.Own),
            ],
            "crm.reports.read",
            "crm.reports.export",
            "crm.opportunities.read",
            "crm.leads.read"
        );
        await using var db = CreateDbContext(rep);
        var (_, restrictedPipe, _, _) = SeedCommercialPortfolio(
            db,
            _tenantId,
            _repUserId,
            _peerUserId
        );

        // Rep has Own scope -> sees only own standard deals (1,200,000 SAR + 400,000 USD), NOT peer (500,000), NOT restricted (900,000)
        var repProvider = new CrmCommercialReportDatasetProvider(CreateQuerySender(db, rep), rep);
        var repResult = await repProvider.BuildDatasetAsync(
            new ReportExecutionContext(_tenantId, _repUserId, ScopeSummaryEn: "Own Records Only")
        );
        repResult.IsSuccess.Should().BeTrue();
        repResult.Value.ScopeBadgeLabel.Should().Be("Own Records Only");
        var sarOwn = repResult.Value.Sections![0].Rows.First(r => r["currency"] == "SAR");
        sarOwn["openAmount"].Should().Be("1,200,000.00");
        repResult.Value.KpiCards![2].DeltaText.Should().StartWith("2 leads"); // only rep's 2 leads, not peer's lead

        // Manager with TenantAll but WITHOUT Restricted Pipeline ACL -> sees 1,700,000 SAR (excludes 900,000 restricted)
        var manager = CreateActor(
            _tenantId,
            _managerUserId,
            [
                MakeGrant("crm.reports.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.TenantAll),
            ],
            "crm.reports.read",
            "crm.reports.export",
            "crm.opportunities.read",
            "crm.leads.read"
        );
        var mgrProvider = new CrmCommercialReportDatasetProvider(
            CreateQuerySender(db, manager),
            manager
        );
        var preAcl = await mgrProvider.BuildDatasetAsync(
            new ReportExecutionContext(_tenantId, _managerUserId)
        );
        preAcl
            .Value.Sections![0]
            .Rows.First(r => r["currency"] == "SAR")["openAmount"]
            .Should()
            .Be("1,700,000.00");

        // Grant explicit CrmPipelineAccess for manager on restricted pipeline -> now 2,600,000 SAR
        db.PipelineAccessEntries.Add(
            new CrmPipelineAccess
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = restrictedPipe.Id,
                PrincipalKind = "User",
                PrincipalId = _managerUserId,
                AccessLevel = CrmPipelineAccessLevel.Viewer,
                GrantedByUserId = _managerUserId,
                GrantedAtUtc = DateTime.UtcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var postAcl = await mgrProvider.BuildDatasetAsync(
            new ReportExecutionContext(_tenantId, _managerUserId)
        );
        postAcl
            .Value.Sections![0]
            .Rows.First(r => r["currency"] == "SAR")["openAmount"]
            .Should()
            .Be("2,600,000.00");
    }

    [Fact]
    public async Task BuildDatasetAsync_WhenEstimatedAmountRestrictedByFls_RedactsMonetaryFields()
    {
        var actor = CreateActor(
            _tenantId,
            _managerUserId,
            [MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.TenantAll)],
            "crm.reports.read",
            "crm.reports.export"
        );
        await using var db = CreateDbContext(actor);
        SeedCommercialPortfolio(db, _tenantId, _repUserId, _peerUserId);

        var provider = new CrmCommercialReportDatasetProvider(
            CreateQuerySender(db, actor, maskEstimatedAmount: true),
            actor
        );

        var res = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                _tenantId,
                _managerUserId,
                Locale: "en",
                RequestedFormat: CoreDocumentFormat.Pdf
            )
        );

        res.IsSuccess.Should().BeTrue();
        var doc = res.Value;
        doc.KpiCards![0].Value.Should().Be("Restricted (FLS)");
        doc.KpiCards[0].IsAlert.Should().BeTrue();
        doc.Sections![0].Rows.All(r => r["openAmount"] == "Restricted").Should().BeTrue();
        doc.Sections[1].Rows.All(r => r["totalAmount"] == "Restricted").Should().BeTrue();
        doc.Footnotes.Should()
            .Contain(n => n.Contains("Field-Level Security", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BuildDatasetAsync_DeniesCallerWithoutReportsReadPermission()
    {
        var unauthorized = CreateActor(_tenantId, _repUserId, null, "crm.leads.read");
        await using var db = CreateDbContext(unauthorized);

        var provider = new CrmCommercialReportDatasetProvider(
            CreateQuerySender(db, unauthorized),
            unauthorized
        );

        var res = await provider.BuildDatasetAsync(
            new ReportExecutionContext(_tenantId, _repUserId)
        );
        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("CRM_FORBIDDEN");
    }

    [Fact]
    public void CrmModule_HasZeroThirdPartyDocumentLibraryDependencies()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            dir is not null
            && !Directory.Exists(Path.Combine(dir.FullName, "src", "Modules", "CRM"))
        )
            dir = dir.Parent;
        dir.Should().NotBeNull();

        var crmRoot = Path.Combine(dir!.FullName, "src", "Modules", "CRM");
        var bannedLibs = new[]
        {
            "QuestPDF",
            "ClosedXML",
            "CsvHelper",
            "SkiaSharp",
            "DocumentFormat.OpenXml",
        };

        foreach (var file in Directory.EnumerateFiles(crmRoot, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(crmRoot, file).Replace('\\', '/');
            if (rel.Contains("/obj/") || rel.Contains("/bin/"))
                continue;
            var content = File.ReadAllText(file);
            foreach (var lib in bannedLibs)
            {
                content
                    .Should()
                    .NotContain($"using {lib}", $"CRM must never directly depend on {lib} ({rel})");
            }
        }
    }

    [Fact]
    public async Task RenderReportAsync_ProducesValidEnAndArPdf_Xlsx_AndCsv_AndNeutralizesCsvFormulas()
    {
        QuestPdfLicenseInitializer.Configure(new ConfigurationBuilder().Build());
        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );

        var manager = CreateActor(
            _tenantId,
            _managerUserId,
            [
                MakeGrant("crm.reports.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.TenantAll),
            ],
            "crm.reports.read",
            "crm.reports.export",
            "crm.opportunities.read",
            "crm.leads.read"
        );
        await using var db = CreateDbContext(manager);
        var (_, _, discovery, _) = SeedCommercialPortfolio(db, _tenantId, _repUserId, _peerUserId);
        // Inject an adversarial stage label to verify CWE-1236 formula neutralization in CSV
        discovery.LabelEn = "=CMD(\"calc\") Discovery";
        await db.SaveChangesAsync();

        var provider = new CrmCommercialReportDatasetProvider(
            CreateQuerySender(db, manager),
            manager
        );

        // 1. EN PDF
        var enPdfModel = (
            await provider.BuildDatasetAsync(
                new ReportExecutionContext(
                    _tenantId,
                    _managerUserId,
                    Locale: "en",
                    FromUtc: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
                    ToUtc: new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
                    RequestedFormat: CoreDocumentFormat.Pdf,
                    ScopeSummaryEn: "All Tenant Records",
                    ScopeSummaryAr: "كافة سجلات المستأجر"
                )
            )
        ).Value;
        var enBrand = DocumentBrandContext.CreateScripeDefault("en", "Al-Ahly SC");
        var enPdf = await renderEngine.RenderReportAsync(
            enPdfModel,
            enBrand,
            CoreDocumentFormat.Pdf
        );
        enPdf.ContentType.Should().Be("application/pdf");
        Encoding.ASCII.GetString(enPdf.Content, 0, 7).Should().Be("%PDF-1.");
        enPdf.Content.Length.Should().BeGreaterThan(5000);

        // 2. AR RTL PDF
        var arPdfModel = (
            await provider.BuildDatasetAsync(
                new ReportExecutionContext(
                    _tenantId,
                    _managerUserId,
                    Locale: "ar",
                    FromUtc: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
                    ToUtc: new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
                    RequestedFormat: CoreDocumentFormat.Pdf,
                    ScopeSummaryEn: "All Tenant Records",
                    ScopeSummaryAr: "كافة سجلات المستأجر"
                )
            )
        ).Value;
        var arBrand = DocumentBrandContext.CreateScripeDefault("ar", "النادي الأهلي");
        var arPdf = await renderEngine.RenderReportAsync(
            arPdfModel,
            arBrand,
            CoreDocumentFormat.Pdf
        );
        arPdf.ContentType.Should().Be("application/pdf");
        Encoding.ASCII.GetString(arPdf.Content, 0, 7).Should().Be("%PDF-1.");
        arPdf.Content.Length.Should().BeGreaterThan(5000);

        // 3. EN XLSX + OpenXmlValidator (0 errors)
        var enXlsxModel = (
            await provider.BuildDatasetAsync(
                new ReportExecutionContext(
                    _tenantId,
                    _managerUserId,
                    Locale: "en",
                    RequestedFormat: CoreDocumentFormat.Xlsx,
                    ScopeSummaryEn: "All Tenant Records"
                )
            )
        ).Value;
        var enXlsx = await renderEngine.RenderReportAsync(
            enXlsxModel,
            enBrand,
            CoreDocumentFormat.Xlsx
        );
        enXlsx.Content.Length.Should().BeGreaterThan(3000);

        using (var ms = new MemoryStream(enXlsx.Content))
        using (var spreadDoc = SpreadsheetDocument.Open(ms, false))
        {
            var validator = new OpenXmlValidator(FileFormatVersions.Microsoft365);
            var validationErrors = validator.Validate(spreadDoc).ToList();
            validationErrors.Should().BeEmpty();

            var sheets = spreadDoc.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>().ToList();
            sheets.Count.Should().BeGreaterThanOrEqualTo(4);
            sheets[0].Name!.Value.Should().Be("Executive Summary");
            sheets
                .Any(s =>
                    s.Name!.Value == "_scripe_meta" && s.State?.Value == SheetStateValues.VeryHidden
                )
                .Should()
                .BeTrue();
        }

        // 4. EN CSV (UTF-8 BOM + CWE-1236 formula neutralization + full parity)
        var enCsvModel = (
            await provider.BuildDatasetAsync(
                new ReportExecutionContext(
                    _tenantId,
                    _managerUserId,
                    Locale: "en",
                    RequestedFormat: CoreDocumentFormat.Csv,
                    ScopeSummaryEn: "All Tenant Records"
                )
            )
        ).Value;
        var enCsv = await renderEngine.RenderReportAsync(
            enCsvModel,
            enBrand,
            CoreDocumentFormat.Csv
        );
        enCsv.Content.Take(3).Should().Equal([0xEF, 0xBB, 0xBF]);
        var csvText = Encoding.UTF8.GetString(enCsv.Content, 3, enCsv.Content.Length - 3);
        csvText.Should().Contain("Pipeline Summary");
        csvText.Should().Contain("Stage Breakdown");
        csvText.Should().Contain("Lead Funnel");
        csvText.Should().Contain("Win/Loss Velocity");
        csvText.Should().Contain("Activities");
        csvText.Should().Contain("\"'=CMD(");

        // Write real Phase 2 sample artifacts when executed in the workspace environment
        if (OperatingSystem.IsWindows() && Directory.Exists(BrainBaseRoot))
        {
            var evidenceDir = Path.Combine(EvidenceBrainRoot, "phase2-evidence");
            Directory.CreateDirectory(evidenceDir);
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDir, "crm-executive-report-en.pdf"),
                enPdf.Content
            );
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDir, "crm-executive-report-ar.pdf"),
                arPdf.Content
            );
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDir, "crm-executive-report-en.xlsx"),
                enXlsx.Content
            );
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDir, "crm-executive-report-en.csv"),
                enCsv.Content
            );
        }
    }
}
