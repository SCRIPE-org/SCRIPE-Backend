using AwesomeAssertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Reports;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// ComplianceReport.TenantId is nullable with an explicit "null means platform-level/global
/// report" design (see the doc comment on ComplianceReport.TenantId), mirroring RetentionPolicy
/// and DataSubjectRequest. The Generate handler used to check Compliance.Reports.MaxPerMonth
/// against request.TenantId unconditionally, with the controller coalescing a no-tenant caller
/// to Guid.Empty first -- so with the default limit of 0, every global report generation was
/// rejected outright. The quota now only applies when there IS a real tenant (mirrors
/// CreateRetentionPolicyCommandHandler / SubmitDsrCommandHandler), and a null TenantId flows all
/// the way through, unmodified, to the persisted entity.
/// </summary>
public sealed class GenerateComplianceReportCommandHandlerTests
{
    private readonly IComplianceReportRepository _reportRepo =
        Substitute.For<IComplianceReportRepository>();
    private readonly IRegulationProfileRepository _regulationRepo =
        Substitute.For<IRegulationProfileRepository>();
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly GenerateComplianceReportCommandHandler _handler;

    public GenerateComplianceReportCommandHandlerTests()
    {
        _handler = new GenerateComplianceReportCommandHandler(
            _reportRepo,
            _regulationRepo,
            _unitOfWork,
            _enc,
            _featureChecker
        );
        _enc.Encrypt(Arg.Any<Guid>()).Returns("encrypted-report-id");
    }

    // RegulationCode is left null so the handler skips the regulation lookup entirely --
    // keeps this test focused on the quota / TenantId behavior only.
    private static GenerateComplianceReportCommand Command(Guid? tenantId) =>
        new(tenantId, "DSR_Summary", null, null, null);

    [Fact]
    public async Task Handle_NoTenantContext_SkipsQuotaCheck_AndGeneratesGenuineGlobalReport()
    {
        ComplianceReport? saved = null;
        await _reportRepo.AddAsync(
            Arg.Do<ComplianceReport>(r => saved = r),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(tenantId: null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!
            .TenantId.Should()
            .BeNull(
                "a no-tenant caller generates a genuine global report, not a Guid.Empty-tenant row"
            );

        // The real bug: previously the quota was checked against request.TenantId with no
        // no-tenant guard at all, and the controller coalesced a no-tenant caller to Guid.Empty
        // before that -- so with the default Compliance.Reports.MaxPerMonth limit of 0, every
        // global report generation was rejected outright.
        await _featureChecker.DidNotReceiveWithAnyArgs().GetLimitAsync(default, default!, default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithTenantContext_StillEnforcesQuota_RejectsAtLimit()
    {
        // Sanity check that the Pattern-B skip only applies to the no-tenant case -- a real
        // tenant is still subject to the quota exactly as before.
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(tenantId, "Compliance.Reports.MaxPerMonth", Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _handler.Handle(Command(tenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _reportRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<ComplianceReport>(), Arg.Any<CancellationToken>());
    }
}
