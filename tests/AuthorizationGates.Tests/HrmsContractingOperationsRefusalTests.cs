using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.DailyWages;
using Hrms.Application.Commands.EmployeeOperations;
using Hrms.Application.Commands.EndOfService;
using Hrms.Application.Commands.ProjectCosts;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Negative authorization tests proving fail-closed tenant and site-scope refusals across
/// HRMS contracting operations command handlers.
/// </summary>
public sealed class HrmsContractingOperationsRefusalTests
{
    private static ICurrentUser NoTenantUser()
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns((Guid?)null);
        user.EffectiveTenantId.Returns((Guid?)null);
        user.Id.Returns(Guid.NewGuid());
        user.Roles.Returns(Array.Empty<string>());
        user.HasPermission(Arg.Any<string>()).Returns(false);
        return user;
    }

    [Fact]
    [AuthorizationRefusal(typeof(CreateDailyWageEntryCommandHandler), "refuses when caller has no tenant context")]
    public async Task CreateDailyWageEntry_RefusesWithoutTenant()
    {
        var handler = new CreateDailyWageEntryCommandHandler(
            Substitute.For<IDailyWageAttendanceEntryRepository>(),
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<IHrmsProjectRepository>(),
            Substitute.For<IConstructionSiteRepository>(),
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IIdEncryptionService>(),
            NoTenantUser()
        );
        var result = await handler.Handle(
            new CreateDailyWageEntryCommand(new CreateDailyWageEntryRequest("s", null, null, DateOnly.FromDateTime(DateTime.UtcNow), 1m)),
            CancellationToken.None
        );
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    [AuthorizationRefusal(typeof(SubmitForemanMusterCommandHandler), "refuses unassigned site foreman and callers without tenant context")]
    public async Task SubmitForemanMuster_RefusesWithoutTenantAndUnassignedSite()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var projId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("p").Returns(projId);
        enc.TryDecrypt("s").Returns(siteId);

        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(new ConstructionSite
        {
            Id = siteId,
            TenantId = tenantId,
            ProjectId = projId,
            Project = new HrmsProject { Id = projId, TenantId = tenantId },
        });
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();
        assignRepo.ListAsync(projId, null, null, true, Arg.Any<CancellationToken>()).Returns(Array.Empty<ProjectStaffAssignment>());
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdentityUserIdAsync(tenantId, userId, Arg.Any<CancellationToken>()).Returns(new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
        });

        var noTenantHandler = new SubmitForemanMusterCommandHandler(
            Substitute.For<IDailyWageAttendanceEntryRepository>(),
            Substitute.For<IHrmsProjectRepository>(),
            siteRepo,
            assignRepo,
            staffRepo,
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            enc,
            NoTenantUser()
        );
        var noTenant = await noTenantHandler.Handle(
            new SubmitForemanMusterCommand(new SubmitForemanMusterRequest("p", "s", new DateOnly(2026, 12, 1), true, [new("w", MusterAttendanceState.Present)])),
            CancellationToken.None
        );
        Assert.True(noTenant.IsFailure);
        Assert.Equal(ErrorType.Forbidden, noTenant.Error.Type);

        var restrictedUser = Substitute.For<ICurrentUser>();
        restrictedUser.TenantId.Returns(tenantId);
        restrictedUser.Id.Returns(userId);
        restrictedUser.Roles.Returns(Array.Empty<string>());
        restrictedUser.HasPermission(Arg.Any<string>()).Returns(false);

        var siteHandler = new SubmitForemanMusterCommandHandler(
            Substitute.For<IDailyWageAttendanceEntryRepository>(),
            Substitute.For<IHrmsProjectRepository>(),
            siteRepo,
            assignRepo,
            staffRepo,
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            enc,
            restrictedUser
        );
        var siteDenied = await siteHandler.Handle(
            new SubmitForemanMusterCommand(new SubmitForemanMusterRequest("p", "s", new DateOnly(2026, 12, 1), true, [new("w", MusterAttendanceState.Present)])),
            CancellationToken.None
        );
        Assert.True(siteDenied.IsFailure);
        Assert.Equal(ErrorType.Forbidden, siteDenied.Error.Type);
        Assert.Equal("SiteAccessDenied", siteDenied.Error.Code);
    }

    [Fact]
    [AuthorizationRefusal(typeof(CreateEmployeeAdvanceCommandHandler), "refuses when caller has no tenant context")]
    public async Task CreateEmployeeAdvance_RefusesWithoutTenant()
    {
        var handler = new CreateEmployeeAdvanceCommandHandler(
            Substitute.For<IEmployeeAdvanceRepository>(),
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IIdEncryptionService>(),
            NoTenantUser()
        );
        var result = await handler.Handle(
            new CreateEmployeeAdvanceCommand(new CreateEmployeeAdvanceRequest("s", 1000m, 2, 2026, 12)),
            CancellationToken.None
        );
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    [AuthorizationRefusal(typeof(CalculateEndOfServiceSettlementCommandHandler), "refuses when caller has no tenant context")]
    public async Task CalculateEndOfService_RefusesWithoutTenant()
    {
        var handler = new CalculateEndOfServiceSettlementCommandHandler(
            Substitute.For<IEndOfServiceSettlementRepository>(),
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<ILeaveBalanceRepository>(),
            Substitute.For<IEmployeeAdvanceRepository>(),
            Substitute.For<IEmployeePenaltyRepository>(),
            Substitute.For<IEmployeeCustodyRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IIdEncryptionService>(),
            NoTenantUser()
        );
        var result = await handler.Handle(
            new CalculateEndOfServiceSettlementCommand(new CalculateEndOfServiceRequest("s", new DateOnly(2026, 12, 1), EndOfServiceReason.Resignation)),
            CancellationToken.None
        );
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    [AuthorizationRefusal(typeof(GenerateProjectLabourCostAllocationCommandHandler), "refuses when caller has no tenant context")]
    public async Task GenerateProjectLabourCostAllocation_RefusesWithoutTenant()
    {
        var handler = new GenerateProjectLabourCostAllocationCommandHandler(
            Substitute.For<IProjectLabourCostRepository>(),
            Substitute.For<IPayrollRunRepository>(),
            Substitute.For<IDailyWageAttendanceEntryRepository>(),
            Substitute.For<IAttendanceRecordRepository>(),
            Substitute.For<IProjectStaffAssignmentRepository>(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IIdEncryptionService>(),
            NoTenantUser()
        );
        var result = await handler.Handle(
            new GenerateProjectLabourCostAllocationCommand(new GenerateProjectLabourCostRequest("run")),
            CancellationToken.None
        );
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }
}
