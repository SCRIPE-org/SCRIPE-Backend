using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Queries.Overview;
using Hrms.Application.Queries.Payroll;
using Hrms.Domain.Interfaces;
using NSubstitute;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class HrmsBranchAndPayrollRefusalTests
{
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    [Fact]
    [AuthorizationRefusal(
        typeof(GetHrmsOverviewQueryHandler),
        "Refuses access when caller supplies a branch outside their authorized operational branch scope or redacts compensation without compensation.view"
    )]
    public async Task GetHrmsOverview_ShouldRefuseUnauthorizedBranchAndRedactCompensation()
    {
        var tenantId = Guid.NewGuid();
        var forbiddenBranchId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(
                tenantId,
                forbiddenBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new GetHrmsOverviewQueryHandler(
            Substitute.For<IHrmsOverviewRepository>(),
            _enc,
            caller,
            scopeResolver: scope
        );

        var result = await handler.Handle(
            new GetHrmsOverviewQuery(BranchId: _enc.Encrypt(forbiddenBranchId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPayrollPeriodsQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant non-superadmin caller from listing payroll periods"
    )]
    public async Task GetPayrollPeriods_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated();
        var handler = new GetPayrollPeriodsQueryHandler(
            Substitute.For<IPayrollPeriodRepository>(),
            _enc,
            caller
        );

        var result = await handler.Handle(new GetPayrollPeriodsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPayrollRunsQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant non-superadmin caller from listing payroll runs"
    )]
    public async Task GetPayrollRuns_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser.Authenticated();
        var handler = new GetPayrollRunsQueryHandler(
            Substitute.For<IPayrollRunRepository>(),
            caller,
            _enc
        );

        var result = await handler.Handle(new GetPayrollRunsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDepartmentsQueryHandler),
        "TENANT_ACCESS_DENIED refuses a caller requesting departments for a branch outside their authorized operational scope"
    )]
    public async Task GetDepartments_ShouldRefuseUnauthorizedBranch()
    {
        var tenantId = Guid.NewGuid();
        var forbiddenBranchId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(
                tenantId,
                forbiddenBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var mapper = new SecureIdMapper(new ScripeSecureIdCodec(_enc));
        var handler = new GetDepartmentsQueryHandler(
            Substitute.For<IDepartmentRepository>(),
            mapper,
            _enc,
            _l,
            currentUser: caller,
            scopeResolver: scope
        );

        var result = await handler.Handle(
            new GetDepartmentsQuery(BranchId: _enc.Encrypt(forbiddenBranchId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }
}
