using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Security;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Queries;
using Hrms.Application.Queries.Overview;
using Hrms.Application.Queries.Payroll;
using Hrms.Application.Queries.Recruitment;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Queries;

/// <summary>
/// Proves fail-closed branch operational scope enforcement across HRMS query families
/// and explicit tenant-context rejection on payroll list queries.
/// </summary>
public sealed class HrmsBranchScopeAndPayrollTenantGuardTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedBranchId = Guid.NewGuid();
    private readonly Guid _forbiddenBranchId = Guid.NewGuid();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly SecureIdMapper _ids;

    public HrmsBranchScopeAndPayrollTenantGuardTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                )
                    return g;
                return (Guid?)null;
            });

        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));

        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.IsSuperUser.Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);

        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _allowedBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _forbiddenBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
    }

    [Fact]
    public async Task ExplicitUnauthorizedBranchId_ShouldReturnForbidden_AcrossHrmsQueries()
    {
        var encForbidden = $"enc-{_forbiddenBranchId}";

        var staffHandler = new GetStaffMembersQueryHandler(
            Substitute.For<IStaffMemberRepository>(),
            _idEncryption,
            _ids,
            scopeResolver: _scopeResolver,
            currentUser: _currentUser
        );
        var staffRes = await staffHandler.Handle(
            new GetStaffMembersQuery(HomeBranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(staffRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, staffRes.Error.Type);

        var candHandler = new GetCandidatesQueryHandler(
            Substitute.For<ICandidateRepository>(),
            _idEncryption,
            scopeResolver: _scopeResolver,
            currentUser: _currentUser
        );
        var candRes = await candHandler.Handle(
            new GetCandidatesQuery(IntendedBranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(candRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, candRes.Error.Type);

        var leaveReqHandler = new GetLeaveRequestsQueryHandler(
            Substitute.For<ILeaveRequestRepository>(),
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<ILeaveTypeRepository>(),
            _currentUser,
            _idEncryption,
            _scopeResolver
        );
        var leaveReqRes = await leaveReqHandler.Handle(
            new GetLeaveRequestsQuery(BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(leaveReqRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, leaveReqRes.Error.Type);

        var leaveBalHandler = new GetLeaveBalancesQueryHandler(
            Substitute.For<ILeaveBalanceRepository>(),
            Substitute.For<IStaffMemberRepository>(),
            _idEncryption,
            _currentUser,
            _scopeResolver
        );
        var leaveBalRes = await leaveBalHandler.Handle(
            new GetLeaveBalancesQuery(2026, BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(leaveBalRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, leaveBalRes.Error.Type);

        var attHandler = new GetAttendanceRecordsQueryHandler(
            Substitute.For<IAttendanceRecordRepository>(),
            _currentUser,
            _idEncryption,
            _scopeResolver
        );
        var attRes = await attHandler.Handle(
            new GetAttendanceRecordsQuery(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                BranchId: encForbidden
            ),
            CancellationToken.None
        );
        Assert.False(attRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, attRes.Error.Type);

        var overviewHandler = new GetHrmsOverviewQueryHandler(
            Substitute.For<IHrmsOverviewRepository>(),
            _idEncryption,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var overviewRes = await overviewHandler.Handle(
            new GetHrmsOverviewQuery(BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(overviewRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, overviewRes.Error.Type);

        var censusHandler = new GetWorkforceCensusReportQueryHandler(
            Substitute.For<IHrmsOverviewRepository>(),
            _idEncryption,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );
        var censusRes = await censusHandler.Handle(
            new GetWorkforceCensusReportQuery(BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(censusRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, censusRes.Error.Type);

        var expHandler = new GetExpiringContractsReportQueryHandler(
            Substitute.For<IHrmsOverviewRepository>(),
            _idEncryption,
            _currentUser,
            _scopeResolver
        );
        var expRes = await expHandler.Handle(
            new GetExpiringContractsReportQuery(BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(expRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, expRes.Error.Type);

        var holidayHandler = new GetPublicHolidaysQueryHandler(
            Substitute.For<IPublicHolidayRepository>(),
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );
        var holidayRes = await holidayHandler.Handle(
            new GetPublicHolidaysQuery(2026, BranchId: encForbidden),
            CancellationToken.None
        );
        Assert.False(holidayRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, holidayRes.Error.Type);
    }

    [Fact]
    public async Task PublicHolidays_WithoutBranchFilter_ShouldExcludeOtherBranchHolidaysButKeepNationalHolidays()
    {
        var national = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Year = 2026,
            NameEn = "Eid",
            NameAr = "عيد",
            BranchId = null,
        };
        var allowed = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Year = 2026,
            NameEn = "Cairo Day",
            NameAr = "القاهرة",
            BranchId = _allowedBranchId,
        };
        var forbidden = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Year = 2026,
            NameEn = "Alex Day",
            NameAr = "الاسكندرية",
            BranchId = _forbiddenBranchId,
        };

        var repo = Substitute.For<IPublicHolidayRepository>();
        repo.GetByYearAsync(2026, null, Arg.Any<CancellationToken>())
            .Returns(new List<PublicHoliday> { national, allowed, forbidden });

        _scopeResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { _allowedBranchId });

        var handler = new GetPublicHolidaysQueryHandler(
            repo,
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );
        var res = await handler.Handle(new GetPublicHolidaysQuery(2026), CancellationToken.None);

        Assert.True(res.IsSuccess);
        Assert.Equal(2, res.Value.Count);
        Assert.Contains(res.Value, h => h.NameEn == "Eid");
        Assert.Contains(res.Value, h => h.NameEn == "Cairo Day");
        Assert.DoesNotContain(res.Value, h => h.NameEn == "Alex Day");
    }

    [Fact]
    public async Task PayrollListQueries_WithoutTenantContextAndNotSuperUser_ShouldReturnForbidden()
    {
        var noTenantUser = Substitute.For<ICurrentUser>();
        noTenantUser.TenantId.Returns((Guid?)null);
        noTenantUser.IsSuperUser.Returns(false);

        var periodsHandler = new GetPayrollPeriodsQueryHandler(
            Substitute.For<IPayrollPeriodRepository>(),
            _idEncryption,
            noTenantUser
        );
        var periodsRes = await periodsHandler.Handle(
            new GetPayrollPeriodsQuery(),
            CancellationToken.None
        );
        Assert.False(periodsRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, periodsRes.Error.Type);

        var runsHandler = new GetPayrollRunsQueryHandler(
            Substitute.For<IPayrollRunRepository>(),
            noTenantUser,
            _idEncryption
        );
        var runsRes = await runsHandler.Handle(new GetPayrollRunsQuery(), CancellationToken.None);
        Assert.False(runsRes.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, runsRes.Error.Type);
    }
}
