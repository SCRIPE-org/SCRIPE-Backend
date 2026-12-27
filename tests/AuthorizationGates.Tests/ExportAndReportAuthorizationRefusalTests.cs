using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Compliance.Application.Queries.Dashboard;
using Compliance.Application.Queries.Dsr;
using Compliance.Application.Queries.Reports;
using Compliance.Application.Services;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;
using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Identity.Application.Queries.Audit;
using Identity.Application.Queries.Dashboard;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for export, report, opportunity FLS, and subscription query authority guards.
/// Proves every permission, tenant/global ownership, membership-context, and field-level security
/// gate returns an explicit refusal before touching target records or rendering exports.
/// </summary>
public sealed class ExportAndReportAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ActorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EntityId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ICurrentUser CreateMembershipCaller(Guid tenantId, params string[] permissions)
    {
        var user = Substitute.For<ICurrentUser>();
        var perms = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
        user.Id.Returns(ActorId);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsMembershipContext.Returns(true);
        user.IsSystemProtectedUser.Returns(false);
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns((Guid?)null);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Permissions.Returns(perms);
        user.HasPermission(Arg.Any<string>()).Returns(ci => perms.Contains(ci.Arg<string>()));
        return user;
    }

    // ── Identity: Audit & Dashboard Exports ─────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportAuditLogsQueryHandler),
        "audit.export permission gates exporting audit logs"
    )]
    public async Task ExportAuditLogs_ShouldRefuse_WhenCallerLacksAuditExportPermission()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("audit.view", "dashboard.view");

        var handler = new ExportAuditLogsQueryHandler(repo, dataScope, exportService, caller);
        var result = await handler.Handle(new ExportAuditLogsQuery("csv"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await dataScope
            .DidNotReceive()
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await exportService
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExportAuditLogs_ShouldReachPastGate_WhenCallerHasAuditExportPermission()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.export", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new List<Guid> { TenantA }));
        repo.GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<Core.Domain.Entities.AuditLog>([], 0, 1, 10000));
        exportService
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(new GeneratedDocumentFile([1, 2, 3], "text/csv", "audit.csv")));

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("audit.export");

        var handler = new ExportAuditLogsQueryHandler(repo, dataScope, exportService, caller);
        var result = await handler.Handle(new ExportAuditLogsQuery("csv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await exportService
            .Received(1)
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("dashboard.view")]
    [InlineData("audit.export")]
    [AuthorizationRefusal(
        typeof(ExportDashboardOverviewQueryHandler),
        "both dashboard.view and audit.export permissions are required to export overview telemetry"
    )]
    public async Task ExportDashboardOverview_ShouldRefuse_WhenCallerLacksEitherRequiredPermission(
        string singlePermission
    )
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(singlePermission);

        var handler = new ExportDashboardOverviewQueryHandler(
            repo,
            dataScope,
            exportService,
            caller
        );
        var result = await handler.Handle(
            new ExportDashboardOverviewQuery("csv"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await exportService
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportDashboardAnalyticsQueryHandler),
        "both dashboard.view and audit.export permissions are required to export analytics telemetry"
    )]
    public async Task ExportDashboardAnalytics_ShouldRefuse_WhenCallerOnlyHasDashboardView()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("dashboard.view");

        var handler = new ExportDashboardAnalyticsQueryHandler(
            repo,
            dataScope,
            exportService,
            caller
        );
        var result = await handler.Handle(
            new ExportDashboardAnalyticsQuery("csv"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await exportService
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("security.view")]
    [InlineData("audit.export")]
    [AuthorizationRefusal(
        typeof(ExportDashboardSecurityQueryHandler),
        "both security.view and audit.export permissions gate exporting security dashboard telemetry"
    )]
    public async Task ExportDashboardSecurity_ShouldRefuse_WhenCallerLacksEitherRequiredPermission(
        string singlePermission
    )
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("dashboard.view", singlePermission);

        var handler = new ExportDashboardSecurityQueryHandler(
            repo,
            dataScope,
            exportService,
            caller
        );
        var result = await handler.Handle(
            new ExportDashboardSecurityQuery("csv"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await exportService
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── CRM: UpdateOpportunityCommandHandler ────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateOpportunityCommandHandler),
        "crm.opportunities.update permission gates updating CRM opportunities"
    )]
    public async Task UpdateOpportunity_ShouldRefuse_WhenCallerLacksUpdatePermission()
    {
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("crm.opportunities.view");

        var handler = new UpdateOpportunityCommandHandler(
            oppRepo,
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            uow,
            Substitute.For<ICrmIdempotencyStore>(),
            caller,
            Substitute.For<ICrmRecordVisibilityPolicy>(),
            new FakeIdEncryptionService(),
            fls
        );

        var result = await handler.Handle(
            new UpdateOpportunityCommand(EntityId.ToString(), Title: "Renamed Deal"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await oppRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateOpportunityCommandHandler),
        "field-level security forbids submitting restricted opportunity fields even with zero amounts"
    )]
    public async Task UpdateOpportunity_ShouldRefuse_WhenRestrictedFieldIsSubmittedExplicitly()
    {
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "EstimatedAmount" });

        oppRepo
            .GetByIdWithTrackingAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmOpportunity
                {
                    Id = EntityId,
                    TenantId = TenantA,
                    Title = "Existing",
                }
            );
        visibility
            .CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("crm.opportunities.update");

        var handler = new UpdateOpportunityCommandHandler(
            oppRepo,
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            uow,
            Substitute.For<ICrmIdempotencyStore>(),
            caller,
            visibility,
            new FakeIdEncryptionService(),
            fls
        );

        var result = await handler.Handle(
            new UpdateOpportunityCommand(
                EntityId.ToString(),
                EstimatedAmount: 0m,
                IdempotencyKey: "idem-opportunity-fls-001"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Message.Should().NotContain("EstimatedAmount");
        result.Error.Message.Should().Contain("crm.opportunities");
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Compliance Reports ──────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetComplianceReportsQueryHandler),
        "compliance_reports.view permission gates listing compliance reports"
    )]
    public async Task GetComplianceReports_ShouldRefuse_WhenCallerLacksComplianceReportsView()
    {
        var reportRepo = Substitute.For<IComplianceReportRepository>();
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var handler = new GetComplianceReportsQueryHandler(
            reportRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            caller
        );
        var result = await handler.Handle(
            new GetComplianceReportsQuery(TenantA),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await reportRepo
            .DidNotReceive()
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ComplianceReport, bool>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetComplianceReportByIdQueryHandler),
        "compliance_reports.view permission gates fetching compliance report details"
    )]
    public async Task GetComplianceReportById_ShouldRefuse_WhenCallerLacksPermissionOrRequestsGlobalReport()
    {
        var reportRepo = Substitute.For<IComplianceReportRepository>();
        var unprivilegedCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var handler = new GetComplianceReportByIdQueryHandler(
            reportRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            unprivilegedCaller
        );
        var forbiddenResult = await handler.Handle(
            new GetComplianceReportByIdQuery(EntityId),
            CancellationToken.None
        );

        forbiddenResult.IsFailure.Should().BeTrue();
        forbiddenResult.Error.Type.Should().Be(ErrorType.Forbidden);
        forbiddenResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        reportRepo
            .GetByIdAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(
                new ComplianceReport
                {
                    Id = EntityId,
                    TenantId = null,
                    ReportType = "GDPR",
                    Title = "Global Report",
                }
            );
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("compliance_reports.view");
        var tenantHandler = new GetComplianceReportByIdQueryHandler(
            reportRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            tenantCaller
        );
        var globalLeakResult = await tenantHandler.Handle(
            new GetComplianceReportByIdQuery(EntityId),
            CancellationToken.None
        );

        globalLeakResult.IsFailure.Should().BeTrue();
        globalLeakResult.Error.Type.Should().Be(ErrorType.Forbidden);
        globalLeakResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var nonSuperPlatformCaller = FakeCurrentUser
            .Authenticated()
            .WithPermissions("compliance_reports.view");
        var nonSuperPlatformHandler = new GetComplianceReportByIdQueryHandler(
            reportRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            nonSuperPlatformCaller
        );
        var platformGlobalRefusal = await nonSuperPlatformHandler.Handle(
            new GetComplianceReportByIdQuery(EntityId),
            CancellationToken.None
        );
        platformGlobalRefusal.IsFailure.Should().BeTrue();
        platformGlobalRefusal.Error.Type.Should().Be(ErrorType.Forbidden);
        platformGlobalRefusal.Error.Code.Should().Be(ErrorCodes.Forbidden);

        reportRepo
            .GetByIdAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(
                new ComplianceReport
                {
                    Id = EntityId,
                    TenantId = TenantA,
                    ReportType = "GDPR",
                    Title = "Tenant A Report",
                }
            );
        var platformTenantRefusal = await nonSuperPlatformHandler.Handle(
            new GetComplianceReportByIdQuery(EntityId),
            CancellationToken.None
        );
        platformTenantRefusal.IsFailure.Should().BeTrue();
        platformTenantRefusal.Error.Type.Should().Be(ErrorType.Forbidden);
        platformTenantRefusal.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DownloadComplianceReportQueryHandler),
        "compliance_reports.view permission and tenant/global ownership gate downloading compliance report exports"
    )]
    public async Task DownloadComplianceReport_ShouldRefuse_WhenCallerLacksPermissionOrRequestsGlobalReport()
    {
        var reportRepo = Substitute.For<IComplianceReportRepository>();
        var unprivilegedCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var handler = new DownloadComplianceReportQueryHandler(
            reportRepo,
            unprivilegedCaller,
            idEncryption: new FakeIdEncryptionService()
        );
        var forbiddenResult = await handler.Handle(
            new DownloadComplianceReportQuery(EntityId, TenantA.ToString(), "csv"),
            CancellationToken.None
        );

        forbiddenResult.IsFailure.Should().BeTrue();
        forbiddenResult.Error.Type.Should().Be(ErrorType.Forbidden);
        forbiddenResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        reportRepo
            .GetByIdAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(
                new ComplianceReport
                {
                    Id = EntityId,
                    TenantId = null,
                    ReportType = "GDPR",
                    Title = "Global Report",
                }
            );
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("compliance_reports.view");
        var tenantHandler = new DownloadComplianceReportQueryHandler(
            reportRepo,
            tenantCaller,
            idEncryption: new FakeIdEncryptionService()
        );
        var globalLeakResult = await tenantHandler.Handle(
            new DownloadComplianceReportQuery(EntityId, TenantA.ToString(), "csv"),
            CancellationToken.None
        );

        globalLeakResult.IsFailure.Should().BeTrue();
        globalLeakResult.Error.Type.Should().Be(ErrorType.Forbidden);
        globalLeakResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var nonSuperPlatformCaller = FakeCurrentUser
            .Authenticated()
            .WithPermissions("compliance_reports.view");
        var nonSuperPlatformHandler = new DownloadComplianceReportQueryHandler(
            reportRepo,
            nonSuperPlatformCaller,
            idEncryption: new FakeIdEncryptionService()
        );
        var platformGlobalRefusal = await nonSuperPlatformHandler.Handle(
            new DownloadComplianceReportQuery(EntityId, string.Empty, "csv"),
            CancellationToken.None
        );
        platformGlobalRefusal.IsFailure.Should().BeTrue();
        platformGlobalRefusal.Error.Type.Should().Be(ErrorType.Forbidden);
        platformGlobalRefusal.Error.Code.Should().Be(ErrorCodes.Forbidden);

        reportRepo
            .GetByIdAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(
                new ComplianceReport
                {
                    Id = EntityId,
                    TenantId = TenantA,
                    ReportType = "GDPR",
                    Title = "Tenant A Report",
                }
            );
        var platformTenantRefusal = await nonSuperPlatformHandler.Handle(
            new DownloadComplianceReportQuery(EntityId, string.Empty, "csv"),
            CancellationToken.None
        );
        platformTenantRefusal.IsFailure.Should().BeTrue();
        platformTenantRefusal.Error.Type.Should().Be(ErrorType.Forbidden);
        platformTenantRefusal.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GetComplianceReports_ShouldNotLeakGlobalOrCrossTenantReports_ToNonSuperUserPlatformCaller()
    {
        var reportRepo = Substitute.For<IComplianceReportRepository>();
        var caller = FakeCurrentUser.Authenticated().WithPermissions("compliance_reports.view");

        var handler = new GetComplianceReportsQueryHandler(
            reportRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            caller
        );

        var result = await handler.Handle(
            new GetComplianceReportsQuery(TenantId: null, Page: 1, PageSize: 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await reportRepo
            .DidNotReceive()
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ComplianceReport, bool>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── Entitlements: Subscriptions & Receipts ──────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetSubscriptionByIdQueryHandler),
        "subscriptions.view permission, non-membership context, and tenant ownership gate subscription lookup"
    )]
    public async Task GetSubscriptionById_ShouldRefuse_WhenUnauthorizedOrMembershipOrCrossTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetSubscriptionByIdQueryHandler(
            repo,
            new FakeIdEncryptionService(),
            Substitute.For<IMapper>(),
            unprivileged
        );

        var res1 = await handler.Handle(
            new GetSubscriptionByIdQuery(EntityId.ToString()),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var membershipCaller = CreateMembershipCaller(TenantA, "subscriptions.view");
        var membershipHandler = new GetSubscriptionByIdQueryHandler(
            repo,
            new FakeIdEncryptionService(),
            Substitute.For<IMapper>(),
            membershipCaller
        );
        var res2 = await membershipHandler.Handle(
            new GetSubscriptionByIdQuery(EntityId.ToString()),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);

        repo.GetByIdAsync(EntityId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscription { Id = EntityId, TenantId = TenantB });
        var tenantACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");
        var idorHandler = new GetSubscriptionByIdQueryHandler(
            repo,
            new FakeIdEncryptionService(),
            Substitute.For<IMapper>(),
            tenantACaller
        );
        var res3 = await idorHandler.Handle(
            new GetSubscriptionByIdQuery(EntityId.ToString()),
            CancellationToken.None
        );
        res3.IsFailure.Should().BeTrue();
        res3.Error.Type.Should().Be(ErrorType.Forbidden);
        res3.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetTenantSubscriptionsQueryHandler),
        "subscriptions.view permission, non-membership context, and tenant ownership gate tenant subscriptions lookup"
    )]
    public async Task GetTenantSubscriptions_ShouldRefuse_WhenUnauthorizedOrCrossTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetTenantSubscriptionsQueryHandler(
            repo,
            new FakeIdEncryptionService(),
            Substitute.For<IMapper>(),
            unprivileged
        );

        var res1 = await handler.Handle(
            new GetTenantSubscriptionsQuery(TenantA.ToString()),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var callerA = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");
        var permChecker = Substitute.For<IPermissionChecker>();
        permChecker.CanAccessTenantAsync(TenantB, Arg.Any<CancellationToken>()).Returns(false);

        var idorHandler = new GetTenantSubscriptionsQueryHandler(
            repo,
            new FakeIdEncryptionService(),
            Substitute.For<IMapper>(),
            callerA,
            permChecker
        );
        var res2 = await idorHandler.Handle(
            new GetTenantSubscriptionsQuery(TenantB.ToString()),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .GetAllForTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GenerateSubscriptionReceiptQueryHandler),
        "subscriptions.view permission, non-membership context, and tenant ownership gate receipt generation"
    )]
    public async Task GenerateSubscriptionReceipt_ShouldRefuse_WhenUnauthorizedOrCrossTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GenerateSubscriptionReceiptQueryHandler(
            repo,
            Substitute.For<IFeatureOverrideRepository>(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<IDocumentGenerationService>(),
            Substitute.For<ICurrencyExchangeService>(),
            new FakeIdEncryptionService(),
            unprivileged
        );

        var res1 = await handler.Handle(
            new GenerateSubscriptionReceiptQuery(TenantA.ToString()),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var callerA = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");
        var idorHandler = new GenerateSubscriptionReceiptQueryHandler(
            repo,
            Substitute.For<IFeatureOverrideRepository>(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<IDocumentGenerationService>(),
            Substitute.For<ICurrencyExchangeService>(),
            new FakeIdEncryptionService(),
            callerA
        );
        var res2 = await idorHandler.Handle(
            new GenerateSubscriptionReceiptQuery(TenantB.ToString()),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .GetActiveBaseAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDowngradeImpactQueryHandler),
        "subscriptions.view permission, non-membership context, and tenant ownership gate downgrade impact lookup"
    )]
    public async Task GetDowngradeImpact_ShouldRefuse_WhenUnauthorizedOrCrossTenant()
    {
        var validator = Substitute.For<IDowngradeImpactValidator>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetDowngradeImpactQueryHandler(
            new FakeIdEncryptionService(),
            validator,
            unprivileged
        );

        var res1 = await handler.Handle(
            new GetDowngradeImpactQuery(TenantA.ToString(), EntityId.ToString()),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var callerA = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");
        var idorHandler = new GetDowngradeImpactQueryHandler(
            new FakeIdEncryptionService(),
            validator,
            callerA
        );
        var res2 = await idorHandler.Handle(
            new GetDowngradeImpactQuery(TenantB.ToString(), EntityId.ToString()),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
        await validator
            .DidNotReceive()
            .ValidateAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDsrListQueryHandler),
        "compliance_dsr.view permission and platform caller scope gate listing cross-tenant DSRs"
    )]
    public async Task GetDsrList_ShouldRefuse_WhenCallerLacksPermissionOrRequestsForeignTenant()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetDsrListQueryHandler(
            dsrRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            unprivileged
        );
        var res1 = await handler.Handle(
            new GetDsrListQuery(TenantA, null, null, 1, 20, null),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var tenantASuperUser = FakeCurrentUser
            .SuperUser()
            .ForTenant(TenantA)
            .WithPermissions("compliance_dsr.view");
        var crossTenantHandler = new GetDsrListQueryHandler(
            dsrRepo,
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            tenantASuperUser
        );
        var res2 = await crossTenantHandler.Handle(
            new GetDsrListQuery(TenantB, null, null, 1, 20, null),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetComplianceDashboardQueryHandler),
        "compliance_dashboard.view permission and platform caller scope gate compliance dashboard"
    )]
    public async Task GetComplianceDashboard_ShouldRefuse_WhenCallerLacksPermissionOrRequestsForeignTenant()
    {
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var unprivileged = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new GetComplianceDashboardQueryHandler(
            dsrRepo,
            Substitute.For<IConsentSnapshotRepository>(),
            Substitute.For<IRegulationProfileRepository>(),
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            unprivileged
        );
        var res1 = await handler.Handle(
            new GetComplianceDashboardQuery(TenantA),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var tenantASuperUser = FakeCurrentUser
            .SuperUser()
            .ForTenant(TenantA)
            .WithPermissions("compliance_dashboard.view");
        var crossTenantHandler = new GetComplianceDashboardQueryHandler(
            dsrRepo,
            Substitute.For<IConsentSnapshotRepository>(),
            Substitute.For<IRegulationProfileRepository>(),
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>(),
            tenantASuperUser
        );
        var res2 = await crossTenantHandler.Handle(
            new GetComplianceDashboardQuery(TenantB),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportComplianceDashboardQueryHandler),
        "compliance_dashboard.export permission and platform caller scope gate compliance dashboard export"
    )]
    public async Task ExportComplianceDashboard_ShouldRefuse_WhenCallerLacksPermissionOrRequestsForeignTenant()
    {
        var datasetBuilder = new ComplianceDashboardDatasetBuilder(
            Substitute.For<IDataSubjectRequestRepository>(),
            Substitute.For<IConsentSnapshotRepository>(),
            Substitute.For<IRegulationProfileRepository>(),
            new FakeIdEncryptionService(),
            Substitute.For<ITenantInfoResolver>()
        );
        var docGen = Substitute.For<IDocumentGenerationService>();

        var unprivileged = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("compliance_dashboard.view");
        var handler = new ExportComplianceDashboardQueryHandler(
            datasetBuilder,
            docGen,
            unprivileged
        );
        var res1 = await handler.Handle(
            new ExportComplianceDashboardQuery(TenantA, "pdf"),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var tenantASuperUser = FakeCurrentUser
            .SuperUser()
            .ForTenant(TenantA)
            .WithPermissions("compliance_dashboard.export");
        var crossTenantHandler = new ExportComplianceDashboardQueryHandler(
            datasetBuilder,
            docGen,
            tenantASuperUser
        );
        var res2 = await crossTenantHandler.Handle(
            new ExportComplianceDashboardQuery(TenantB, "pdf"),
            CancellationToken.None
        );
        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetAllSubscriptionsQueryHandler),
        "subscriptions.view permission and platform context gate global subscriptions list"
    )]
    public async Task GetAllSubscriptions_ShouldRefuse_WhenCallerLacksPermissionOrIsTenantScoped()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var platformWithoutPerm = FakeCurrentUser.SuperUser();
        var missingPermHandler = new GetAllSubscriptionsQueryHandler(
            repo,
            Substitute.For<ITenantInfoResolver>(),
            new FakeIdEncryptionService(),
            platformWithoutPerm
        );
        var res1 = await missingPermHandler.Handle(
            new GetAllSubscriptionsQuery(),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var tenantCallerWithPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");

        var handler = new GetAllSubscriptionsQueryHandler(
            repo,
            Substitute.For<ITenantInfoResolver>(),
            new FakeIdEncryptionService(),
            tenantCallerWithPerm
        );
        var res2 = await handler.Handle(new GetAllSubscriptionsQuery(), CancellationToken.None);

        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
        res2.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await repo.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ExportSubscriptionsQueryHandler),
        "subscriptions.view permission and platform context gate global subscriptions export"
    )]
    public async Task ExportSubscriptions_ShouldRefuse_WhenCallerLacksPermissionOrIsTenantScoped()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var exportService = Substitute.For<IDocumentGenerationService>();
        var platformWithoutPerm = FakeCurrentUser.SuperUser();
        var missingPermHandler = new ExportSubscriptionsQueryHandler(
            repo,
            Substitute.For<ITenantInfoResolver>(),
            exportService,
            platformWithoutPerm,
            Substitute.For<ICurrencyExchangeService>()
        );
        var res1 = await missingPermHandler.Handle(
            new ExportSubscriptionsQuery("csv"),
            CancellationToken.None
        );
        res1.IsFailure.Should().BeTrue();
        res1.Error.Type.Should().Be(ErrorType.Forbidden);
        res1.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var tenantCallerWithPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("subscriptions.view");

        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            Substitute.For<ITenantInfoResolver>(),
            exportService,
            tenantCallerWithPerm,
            Substitute.For<ICurrencyExchangeService>()
        );
        var res2 = await handler.Handle(
            new ExportSubscriptionsQuery("csv"),
            CancellationToken.None
        );

        res2.IsFailure.Should().BeTrue();
        res2.Error.Type.Should().Be(ErrorType.Forbidden);
        res2.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await repo.DidNotReceive()
            .GetCommercialSubscriptionsPagedAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<int?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await exportService
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }
}
