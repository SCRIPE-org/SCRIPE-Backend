using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Queries.Overview;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Queries.Overview;

public sealed class GetWorkforceCensusReportQueryHandlerTests
{
    private readonly IHrmsOverviewRepository _overviewRepo =
        Substitute.For<IHrmsOverviewRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _deptReader = Substitute.For<IDepartmentReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    [Fact]
    public async Task Handle_ShouldPreserveFilteredTotalCountAndResolveBranchAndDepartmentNames()
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.HasPermission("branches.scope-override").Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _enc.Encrypt(staffId).Returns("enc-staff");
        _enc.Encrypt(branchId).Returns("enc-branch");
        _enc.Encrypt(deptId).Returns("enc-dept");

        var branchSummary = new BranchSummary(branchId, tenantId, "Gezira Main Campus", null, true);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(Result<BranchSummary>.Success(branchSummary));
        _branchReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, BranchSummary> { [branchId] = branchSummary });
        var deptSummary = new DepartmentSummary(
            deptId,
            tenantId,
            "First Team",
            branchId,
            true,
            "DEPT-FTEA",
            "First Team",
            "الفريق الأول"
        );
        _deptReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(Result<DepartmentSummary>.Success(deptSummary));
        _deptReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DepartmentSummary> { [deptId] = deptSummary });

        var row = new WorkforceCensusRow(
            staffId,
            "EMP-000001",
            "Omar",
            "Khaled",
            "Coach",
            null,
            null,
            branchId,
            deptId,
            DateTime.UtcNow.AddDays(-10),
            "Active",
            "Omar Khaled Hassan"
        );

        _overviewRepo
            .GetWorkforceCensusAsync(
                1,
                20,
                null,
                null,
                null,
                "Active",
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<WorkforceCensusRow> { row }, 1));

        var handler = new GetWorkforceCensusReportQueryHandler(
            _overviewRepo,
            _enc,
            _branchReader,
            _deptReader,
            _currentUser,
            scopeResolver: _scopeResolver
        );

        var result = await handler.Handle(
            new GetWorkforceCensusReportQuery(Status: "Active"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().ContainSingle();
        var item = result.Value.Items.First();
        item.FullName.Should().Be("Omar Khaled Hassan");
        item.HomeBranchName.Should().Be("Gezira Main Campus");
        item.PrimaryDepartmentName.Should().Be("First Team");
    }

    [Fact]
    public async Task Handle_ShouldSkipCrossModuleReaderLookupsWithEmptyTenantWhenCallerHasNoTenant()
    {
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _currentUser.TenantId.Returns((Guid?)null);
        _enc.Encrypt(staffId).Returns("enc-staff");
        _enc.Encrypt(branchId).Returns("enc-branch");
        _enc.Encrypt(deptId).Returns("enc-dept");

        var row = new WorkforceCensusRow(
            staffId,
            "EMP-000003",
            "Omar",
            "Khaled",
            null,
            null,
            null,
            branchId,
            deptId,
            DateTime.UtcNow,
            "Active"
        );
        _overviewRepo
            .GetWorkforceCensusAsync(1, 20, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((new List<WorkforceCensusRow> { row }, 1));

        var handler = new GetWorkforceCensusReportQueryHandler(
            _overviewRepo,
            _enc,
            _branchReader,
            _deptReader,
            _currentUser,
            scopeResolver: _scopeResolver
        );

        var result = await handler.Handle(
            new GetWorkforceCensusReportQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _branchReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _branchReader
            .DidNotReceive()
            .GetByIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await _deptReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _deptReader
            .DidNotReceive()
            .GetByIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }
}
