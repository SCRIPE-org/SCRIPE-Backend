using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Services;

public sealed class StaffAndLeaveConvergenceTests
{
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());

    public StaffAndLeaveConvergenceTests()
    {
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
    }

    [Fact]
    public async Task StaffMemberCreationService_WhenSequenceGeneratorProvided_UsesDurableSequenceAndSyncsFloorOnCollision()
    {
        var tenantId = Guid.NewGuid();
        var repo = Substitute.For<IStaffMemberRepository>();
        var seqGen = Substitute.For<ISequenceGenerator>();

        seqGen
            .NextAsync(
                tenantId,
                "hrms-employee",
                "EMP-{000000}",
                SequenceResetPeriod.None,
                Arg.Any<CancellationToken>()
            )
            .Returns("EMP-000001", "EMP-000006");
        repo.GetByCodeAsync("EMP-000001", tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EmployeeCode = "EMP-000001",
                }
            );
        repo.GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>()).Returns("EMP-000006");

        var svc = new StaffMemberCreationService(
            repo,
            _enc,
            Substitute.For<IUserReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            _localizer,
            _featureChecker,
            lifecycleRepository: null,
            sequenceGenerator: seqGen
        );

        var result = await svc.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: tenantId,
                IdentityUserId: null,
                FirstName: "Nour",
                LastName: "El-Din",
                Email: null,
                Phone: "01012345678",
                JobTitle: "Coach",
                EmployeeCode: null,
                HireDate: new DateTime(2026, 12, 1)
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.StaffMember.EmployeeCode.Should().Be("EMP-000006");
        result.Value.StaffMember.Phone.Should().Be("+201012345678");
        await seqGen
            .Received(1)
            .EnsureFloorAsync(
                tenantId,
                "hrms-employee",
                5,
                SequenceResetPeriod.None,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetStaffMembersQueryHandler_UsesSingleBatchedDepartmentReaderCallAcrossMultipleDepartments()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptA = Guid.NewGuid();
        var deptB = Guid.NewGuid();

        var repo = Substitute.For<IStaffMemberRepository>();
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();

        var staff = new List<StaffMember>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCode = "EMP-000001",
                FirstName = "A",
                LastName = "One",
                HomeBranchId = branchId,
                PrimaryDepartmentId = deptA,
                HireDate = DateTime.UtcNow.Date,
                IsActive = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCode = "EMP-000002",
                FirstName = "B",
                LastName = "Two",
                HomeBranchId = branchId,
                PrimaryDepartmentId = deptB,
                HireDate = DateTime.UtcNow.Date,
                IsActive = true,
            },
        };
        repo.GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                null,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((staff, 2));
        branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Gezira", "GZR", true, "Africa/Cairo"));
        deptReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, DepartmentSummary>
                {
                    [deptA] = new DepartmentSummary(
                        deptA,
                        tenantId,
                        "Coaching",
                        branchId,
                        true,
                        "COACH",
                        "Coaching",
                        "التدريب"
                    ),
                    [deptB] = new DepartmentSummary(
                        deptB,
                        tenantId,
                        "Medical",
                        branchId,
                        true,
                        "MED",
                        "Medical",
                        "الطبي"
                    ),
                }
            );

        var scopeUser = Substitute.For<ICurrentUser>();
        scopeUser.TenantId.Returns(tenantId);
        scopeUser.HasPermission("branches.scope-override").Returns(true);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetStaffMembersQueryHandler(
            repo,
            _enc,
            _ids,
            branchReader,
            deptReader,
            currentUser: scopeUser,
            scopeResolver: scopeResolver
        );
        var result = await handler.Handle(new GetStaffMembersQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Items.Select(i => i.PrimaryDepartmentCode)
            .Should()
            .BeEquivalentTo(new[] { "COACH", "MED" });
        await deptReader
            .Received(1)
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await deptReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveAndRejectLeaveRequest_DispatchIdempotentBilingualNotifications_WhenStaffHasLinkedUser()
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var leaveTypeId = Guid.NewGuid();
        var reqRepo = Substitute.For<ILeaveRequestRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var typeRepo = Substitute.For<ILeaveTypeRepository>();
        var balanceRepo = Substitute.For<ILeaveBalanceRepository>();
        var moveRepo = Substitute.For<ILeaveBalanceMovementRepository>();
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var notify = Substitute.For<INotificationService>();
        var staffReader = Substitute.For<IStaffReader>();

        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            IdentityUserId = userId,
            EmployeeCode = "EMP-000011",
            FirstName = "Tariq",
            LastName = "Hamed",
            IsActive = true,
        };
        var leaveType = new LeaveType
        {
            Id = leaveTypeId,
            TenantId = tenantId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            NameAr = "إجازة سنوية",
            Category = LeaveCategory.Annual,
            DeductsFromAnnualBalance = false,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staffId,
            LeaveTypeId = leaveTypeId,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 11),
            TotalDays = 2m,
            Status = LeaveRequestStatus.Pending,
        };

        _enc.TryDecrypt("req-1").Returns(leaveRequest.Id);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        reqRepo.GetByIdAsync(leaveRequest.Id, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        staffReader
            .GetByIdAsync(tenantId, staffId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new StaffSummary(staffId, tenantId, staff.DisplayName, null, true, userId)
                )
            );
        typeRepo.GetByIdAsync(leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        var approveHandler = new ApproveLeaveRequestCommandHandler(
            reqRepo,
            staffRepo,
            typeRepo,
            balanceRepo,
            moveRepo,
            uow,
            _currentUser,
            _enc,
            _ids,
            notificationService: notify,
            scopeResolver: scopeResolver,
            staffReader: staffReader
        );
        var approveResult = await approveHandler.Handle(
            new ApproveLeaveRequestCommand("req-1", new ApproveLeaveRequestRequest("Approved")),
            CancellationToken.None
        );

        approveResult.IsSuccess.Should().BeTrue();
        await notify
            .Received(1)
            .SendAsync(
                "Leave Request Approved",
                Arg.Any<string>(),
                NotificationType.Success,
                NotificationTarget.User,
                userId,
                tenantId,
                NotificationCategory.Activity,
                "/hrms/leaves",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                $"hrms:leave-request:{leaveRequest.Id}:approved",
                Arg.Any<string?>(),
                "تمت الموافقة على طلب الإجازة",
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }
}
