using AstraFlow.Assertions;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Reports;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// ComplianceReportResponse previously had no field distinguishing which tenant (or
/// "platform-level, no tenant") a row belonged to. GetComplianceReportsQueryHandler previously
/// compared against a non-nullable TenantId (so a Super Admin's Guid.Empty-coalesced call, per
/// the old controller code, matched no report at all) and never resolved tenant names. The query
/// now supports a genuinely cross-tenant view (null TenantId filter -- Super Admin sees every
/// tenant's reports, mirroring GetDsrListQueryHandler), and TenantName (resolved via
/// ITenantInfoResolver, same pattern as Entitlements.GetInvoicesQueryHandler) makes that
/// cross-tenant list usable.
/// </summary>
public sealed class GetComplianceReportsQueryHandlerTests
{
    private readonly IComplianceReportRepository _reportRepo =
        Substitute.For<IComplianceReportRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ITenantInfoResolver _tenantInfoResolver =
        Substitute.For<ITenantInfoResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetComplianceReportsQueryHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid TenantScopedReportId = Guid.NewGuid();
    private static readonly Guid GlobalReportId = Guid.NewGuid();

    public GetComplianceReportsQueryHandlerTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _handler = new GetComplianceReportsQueryHandler(
            _reportRepo,
            _enc,
            _tenantInfoResolver,
            _currentUser
        );
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc-" + ci.Arg<Guid>());
    }

    [Fact]
    public async Task Handle_ResolvesTenantName_ForTenantScopedRow_AndNull_ForGlobalRow()
    {
        var tenantScoped = new ComplianceReport
        {
            Id = TenantScopedReportId,
            TenantId = TenantId,
            ReportType = "DSR_Summary",
            Title = "DSR Activity Summary",
            IsReady = true,
            GeneratedAt = DateTime.UtcNow,
        };
        var global = new ComplianceReport
        {
            Id = GlobalReportId,
            TenantId = null,
            ReportType = "GDPR_Overview",
            Title = "GDPR Overview Report",
            IsReady = true,
            GeneratedAt = DateTime.UtcNow,
        };

        _reportRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ComplianceReport, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ComplianceReport> { tenantScoped, global });

        _tenantInfoResolver
            .GetByIdsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Single() == TenantId),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [TenantId] = new TenantBasicInfo(TenantId, "Acme Corp", "ACME"),
                }
            );

        // Cross-tenant list: no TenantId filter (Super Admin, per ComplianceReportsController.GetReports).
        var result = await _handler.Handle(
            new GetComplianceReportsQuery(null, 1, 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var payload = result.Value!;
        var itemsProp = payload.GetType().GetProperty("items");
        itemsProp.Should().NotBeNull();
        var items = (List<ComplianceReportResponse>)itemsProp!.GetValue(payload)!;

        items.Should().HaveCount(2);

        var tenantScopedResponse = items.Single(i => i.ReportType == "DSR_Summary");
        tenantScopedResponse
            .TenantName.Should()
            .Be("Acme Corp", "the row has a concrete TenantId that resolves to a real tenant");

        var globalResponse = items.Single(i => i.ReportType == "GDPR_Overview");
        globalResponse.TenantName.Should().BeNull();
    }
}
