using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class ScheduleAwareLeaveTests
{
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo =
        Substitute.For<IStaffScheduleAssignmentRepository>();
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo =
        Substitute.For<IStaffShiftAssignmentRepository>();
    private readonly IPublicHolidayRepository _publicHolidayRepo =
        Substitute.For<IPublicHolidayRepository>();
    private readonly ILeaveRequestRepository _requestRepo =
        Substitute.For<ILeaveRequestRepository>();
    private readonly ILeaveBalanceRepository _balanceRepo =
        Substitute.For<ILeaveBalanceRepository>();
    private readonly ILeaveBalanceMovementRepository _movementRepo =
        Substitute.For<ILeaveBalanceMovementRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly ILeaveTypeRepository _leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
    private readonly IAttendanceRecordRepository _attendanceRepo =
        Substitute.For<IAttendanceRecordRepository>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids;

    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _leaveTypeId = Guid.NewGuid();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly Guid _tenantId = Guid.NewGuid();

    public ScheduleAwareLeaveTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("branches.scope-override").Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _staffRepo
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = _staffId,
                    TenantId = _tenantId,
                    FirstName = "Mohamed",
                    LastName = "Ali",
                    EmployeeCode = "EMP-001",
                }
            );

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                return s.StartsWith("enc-") && Guid.TryParse(s[4..], out var g) ? g : (Guid?)null;
            });
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
    }

    [Fact]
    public async Task CalculateChargeableDays_WhenSpanningRestDaysAndHolidays_ShouldExcludeRestDaysAndHolidays()
    {
        // Arrange
        // Schedule: Sunday-Thursday working (Friday, Saturday Rest Days)
        var schedule = new WorkSchedule
        {
            Id = Guid.NewGuid(),
            Name = "Standard Egypt 5-Day Schedule",
            Days = new List<WorkScheduleDay>
            {
                new()
                {
                    DayOfWeek = DayOfWeek.Sunday,
                    IsWorkingDay = true,
                    ExpectedHours = 8,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Monday,
                    IsWorkingDay = true,
                    ExpectedHours = 8,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Tuesday,
                    IsWorkingDay = true,
                    ExpectedHours = 8,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Wednesday,
                    IsWorkingDay = true,
                    ExpectedHours = 8,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Thursday,
                    IsWorkingDay = true,
                    ExpectedHours = 8,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Friday,
                    IsWorkingDay = false,
                    ExpectedHours = 0,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Saturday,
                    IsWorkingDay = false,
                    ExpectedHours = 0,
                },
            },
        };

        var assignment = new StaffScheduleAssignment
        {
            StaffMemberId = _staffId,
            WorkSchedule = schedule,
            IsPrimary = true,
            EffectiveStartDate = new DateOnly(2026, 1, 1),
            EffectiveEndDate = null,
        };

        _scheduleAssignmentRepo
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<StaffScheduleAssignment> { assignment });

        _shiftAssignmentRepo
            .GetByStaffMemberAndDateRangeAsync(
                _staffId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<StaffShiftAssignment>());

        // 2026-06-04 is Thursday (Working)
        // 2026-06-05 is Friday (Rest Day)
        // 2026-06-06 is Saturday (Rest Day)
        // 2026-06-07 is Sunday (Public Holiday!)
        // 2026-06-08 is Monday (Working)
        // Total Calendar days: 5 (Thursday -> Monday)
        // Chargeable working days: Thursday (1) + Monday (1) = 2 days!
        var holiday = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            NameEn = "National Day",
            Date = new DateOnly(2026, 6, 7),
            Year = 2026,
        };

        _publicHolidayRepo
            .GetByDateRangeAsync(
                new DateOnly(2026, 6, 4),
                new DateOnly(2026, 6, 8),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<PublicHoliday> { holiday });

        var calculator = new ScheduleAwareLeaveCalculator(
            _scheduleAssignmentRepo,
            _shiftAssignmentRepo,
            _publicHolidayRepo
        );

        // Act
        var result = await calculator.CalculateChargeableDaysAsync(
            _staffId,
            new DateOnly(2026, 6, 4),
            new DateOnly(2026, 6, 8)
        );

        // Assert
        result.TotalCalendarDays.Should().Be(5);
        result.TotalChargeableDays.Should().Be(2); // Thursday + Monday
        result.RestDaysCount.Should().Be(2); // Friday + Saturday
        result.PublicHolidaysCount.Should().Be(1); // Sunday
        result.HasScheduleAssigned.Should().BeTrue();
        result.ReviewRequired.Should().BeFalse();
    }

    [Fact]
    public async Task CalculateChargeableDays_WhenNoScheduleAssigned_ShouldFlagReviewRequired()
    {
        // Arrange
        _scheduleAssignmentRepo
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new List<StaffScheduleAssignment>());
        _shiftAssignmentRepo
            .GetByStaffMemberAndDateRangeAsync(
                _staffId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<StaffShiftAssignment>());
        _publicHolidayRepo
            .GetByDateRangeAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<PublicHoliday>());

        var calculator = new ScheduleAwareLeaveCalculator(
            _scheduleAssignmentRepo,
            _shiftAssignmentRepo,
            _publicHolidayRepo
        );

        // Act
        var result = await calculator.CalculateChargeableDaysAsync(
            _staffId,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 5)
        );

        // Assert
        result.HasScheduleAssigned.Should().BeFalse();
        result.ReviewRequired.Should().BeTrue();
        result.ReviewReason.Should().Contain("No active work schedule assigned");
        result.TotalChargeableDays.Should().Be(0);
    }

    [Fact]
    public async Task ApproveLeave_WhenConfirmedAbsenceExists_ShouldFailWithConflictWithoutOverwriting()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Mohamed",
            LastName = "Ali",
            EmployeeCode = "EMP-001",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 3),
            TotalDays = 3,
            Status = LeaveRequestStatus.Pending,
            TenantId = _tenantId,
        };

        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 0,
            CarriedOverDays = 0,
            AdjustedDays = 0,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

        // Explicit Confirmed Absence recorded on 2026-07-02
        var confirmedAbsenceRecord = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Date = new DateOnly(2026, 7, 2),
            IsConfirmedAbsence = true,
            ConfirmedAbsenceReason = "Unexcused AWOL",
        };

        _attendanceRepo
            .GetByDateRangeAsync(
                new DateOnly(2026, 7, 1),
                new DateOnly(2026, 7, 3),
                Arg.Any<Guid?>(),
                _staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord> { confirmedAbsenceRecord });

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            scopeResolver: _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new ApproveLeaveRequestCommand(
                $"enc-{requestId}",
                new ApproveLeaveRequestRequest("Approved by HR")
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("ConfirmedAbsenceConflict");
        result.Error.Message.Should().Contain("confirmed absence is recorded");
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Pending); // Must NOT be approved
    }

    [Fact]
    public async Task ApproveLeave_WhenValid_ShouldCreateOnLeaveAttendanceOverlay()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Mohamed",
            LastName = "Ali",
            EmployeeCode = "EMP-001",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 2),
            TotalDays = 2,
            Status = LeaveRequestStatus.Pending,
            TenantId = _tenantId,
        };

        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 0,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);
        _attendanceRepo
            .GetByDateRangeAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<Guid?>(),
                _staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord>());

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            scopeResolver: _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new ApproveLeaveRequestCommand(
                $"enc-{requestId}",
                new ApproveLeaveRequestRequest("Approved")
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Approved);
        balance.UsedDays.Should().Be(2);

        // Verify AttendanceRecord added for each leave date
        await _attendanceRepo
            .Received(2)
            .AddAsync(
                Arg.Is<AttendanceRecord>(a =>
                    a.Status == AttendanceStatus.OnLeave && a.LeaveRequestId == requestId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAnnualLeaveCarryover_WhenPriorBalanceHasRemainingDays_ShouldRollToNextYearCappedAtLimit()
    {
        // Arrange
        var priorBalance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2025,
            EntitledDays = 21,
            UsedDays = 3, // Remaining: 18 days
        };

        _balanceRepo
            .GetAllForYearAsync(
                2025,
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<LeaveBalance> { priorBalance });

        _staffRepo
            .GetByIdsAsync(Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<StaffMember>
                {
                    new()
                    {
                        Id = _staffId,
                        FirstName = "Sara",
                        LastName = "Hassan",
                        EmployeeCode = "EMP-002",
                    },
                }
            );

        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns((LeaveBalance?)null);

        var handler = new ExecuteAnnualLeaveCarryoverCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var request = new ExecuteCarryoverRequest(
            FromYear: 2025,
            ToYear: 2026,
            BranchId: null,
            MaxCarryoverCap: 15m // Cap at 15 days
        );

        // Act
        var result = await handler.Handle(
            new ExecuteAnnualLeaveCarryoverCommand(request),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ProcessedEmployeesCount.Should().Be(1);
        result.Value.TotalCarriedOverDays.Should().Be(15m); // 18 remaining capped at 15

        await _balanceRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalance>(b => b.LeaveYear == 2026 && b.CarriedOverDays == 15m),
                Arg.Any<CancellationToken>()
            );

        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.Carryover && m.AmountDays == 15m
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RecordLeaveSettlement_WhenValid_ShouldDebitBalanceAndRecordSettlementMovement()
    {
        // Arrange
        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 5, // Remaining: 16
        };

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Nabil",
            EmployeeCode = "EMP-003",
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

        var handler = new RecordLeaveSettlementCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var request = new RecordSettlementRequest(
            StaffMemberId: $"enc-{_staffId}",
            LeaveYear: 2026,
            SettledDays: 10m,
            Reason: "Employee Resignation Exit Settlement"
        );

        // Act
        var result = await handler.Handle(
            new RecordLeaveSettlementCommand(request),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SettledDays.Should().Be(10m);
        result.Value.PreviousRemainingDays.Should().Be(16m);
        result.Value.NewRemainingDays.Should().Be(6m);

        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.Settlement && m.AmountDays == -10m
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetLeaveBalancesSummaryReport_ShouldAggregateMetricsAccurately()
    {
        // Arrange
        var balances = new List<LeaveBalance>
        {
            new()
            {
                StaffMemberId = Guid.NewGuid(),
                LeaveYear = 2026,
                EntitledDays = 21,
                CarriedOverDays = 0,
                AdjustedDays = 0,
                UsedDays = 5,
            }, // Rem: 16
            new()
            {
                StaffMemberId = Guid.NewGuid(),
                LeaveYear = 2026,
                EntitledDays = 30,
                CarriedOverDays = 5,
                AdjustedDays = 0,
                UsedDays = 33,
            }, // Rem: 2 (Low!)
            new()
            {
                StaffMemberId = Guid.NewGuid(),
                LeaveYear = 2026,
                EntitledDays = 15,
                CarriedOverDays = 0,
                AdjustedDays = 0,
                UsedDays = 16,
                RequiresReview = true,
            }, // Rem: -1 (Negative! Needs review!)
        };

        _balanceRepo
            .GetAllForYearAsync(
                2026,
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(balances);

        _staffRepo
            .GetByIdsAsync(Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<StaffMember>());

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetLeaveBalancesSummaryReportQueryHandler(
            _balanceRepo,
            _staffRepo,
            _currentUser,
            _idEncryption,
            scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new GetLeaveBalancesSummaryReportQuery(2026),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var report = result.Value;
        report.TotalEmployees.Should().Be(3);
        report.TotalEntitledDays.Should().Be(66m);
        report.TotalCarriedOverDays.Should().Be(5m);
        report.TotalUsedDays.Should().Be(54m);
        report.LowBalanceCount.Should().Be(1);
        report.NegativeBalanceCount.Should().Be(1);
        report.NeedsReviewCount.Should().Be(1);
    }

    // ── Phase 04 Targeted Closure Regression Tests ──

    [Fact]
    public async Task ExecuteCarryover_WhenRemainingExceedsCap_ShouldNotForfeitAndTrackOutstandingDays()
    {
        // Arrange: 2025 prior balance has 25 days remaining. Policy cap is 15.
        var priorBalance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2025,
            EntitledDays = 30,
            UsedDays = 5, // Remaining: 25 days
        };

        _balanceRepo
            .GetAllForYearAsync(
                2025,
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<LeaveBalance> { priorBalance });

        _staffRepo
            .GetByIdsAsync(Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<StaffMember>
                {
                    new()
                    {
                        Id = _staffId,
                        FirstName = "Ahmed",
                        LastName = "Hassan",
                        EmployeeCode = "EMP-010",
                    },
                }
            );

        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns((LeaveBalance?)null);

        var handler = new ExecuteAnnualLeaveCarryoverCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var request = new ExecuteCarryoverRequest(
            FromYear: 2025,
            ToYear: 2026,
            BranchId: null,
            MaxCarryoverCap: 15m
        );

        // Act
        var result = await handler.Handle(
            new ExecuteAnnualLeaveCarryoverCommand(request),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCarriedOverDays.Should().Be(15m);
        result.Value.TotalOutstandingUncarriedDays.Should().Be(10m);
        result.Value.EmployeesRequiringReviewCount.Should().Be(1);

        // 10 uncarried days must remain in prior balance (not silently deleted or zeroed)
        priorBalance.RemainingDays.Should().Be(10m);
        priorBalance.RequiresReview.Should().BeTrue();
        priorBalance.ReviewReason.Should().Contain("Law 14/2025 Art. 125");

        // Both balances must receive movements (Credit 15 on next year, Transfer-out 15 on prior year)
        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.Carryover && m.AmountDays == 15m
                ),
                Arg.Any<CancellationToken>()
            );
        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.Carryover && m.AmountDays == -15m
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteCarryover_WhenProtectedCategoryHasDisability_ShouldFlagStatutoryEntitlementReview()
    {
        // Arrange: Protected employee with disability (Art. 124 - 45 days)
        var priorBalance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2025,
            EntitledDays = 45,
            UsedDays = 15, // Remaining: 30 days
            HasVerifiedDisability = true,
        };

        _balanceRepo
            .GetAllForYearAsync(
                2025,
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<LeaveBalance> { priorBalance });

        _staffRepo
            .GetByIdsAsync(Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<StaffMember>
                {
                    new()
                    {
                        Id = _staffId,
                        FirstName = "Kareem",
                        LastName = "Fouad",
                        EmployeeCode = "EMP-011",
                    },
                }
            );

        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns((LeaveBalance?)null);

        var handler = new ExecuteAnnualLeaveCarryoverCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new ExecuteAnnualLeaveCarryoverCommand(
                new ExecuteCarryoverRequest(2025, 2026, MaxCarryoverCap: 15m)
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        priorBalance.RequiresReview.Should().BeTrue();
        priorBalance.ReviewReason.Should().Contain("protected disability entitlement (Art. 124)");
        priorBalance.RemainingDays.Should().Be(15m); // 30 - 15 = 15 remaining outstanding
    }

    [Fact]
    public async Task RecordLeaveSettlement_ShouldDistinguishOutstandingBeforeAndAfterAndPreserveRemainder()
    {
        // Arrange
        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 30,
            UsedDays = 10, // Remaining: 20 days
        };

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Nader",
            LastName = "Samir",
            EmployeeCode = "EMP-012",
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

        var handler = new RecordLeaveSettlementCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var request = new RecordSettlementRequest(
            StaffMemberId: $"enc-{_staffId}",
            LeaveYear: 2026,
            SettledDays: 8m,
            Reason: "Partial Exit Clearance Settlement"
        );

        // Act
        var result = await handler.Handle(
            new RecordLeaveSettlementCommand(request) { IdempotencyKey = "test-settle-001" },
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SettledDays.Should().Be(8m);
        result.Value.OutstandingDaysBefore.Should().Be(20m);
        result.Value.OutstandingDaysAfter.Should().Be(12m);
        result.Value.NewRemainingDays.Should().Be(12m);
        balance.RemainingDays.Should().Be(12m); // Outstanding 12 days preserved for employee!
    }

    [Fact]
    public async Task RecordLeaveSettlement_WhenRepeatedWithSameKey_ShouldReturnExistingWithoutDoubleDebit()
    {
        // Arrange
        var existingMovement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            AmountDays = -5m,
            BalanceAfter = 15m,
            Reason = "Prior Settle",
            IdempotencyKey = "idempotent-settle-key",
        };

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Nader",
            LastName = "Samir",
            EmployeeCode = "EMP-012",
        };
        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 1,
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);
        _movementRepo
            .GetByIdempotencyKeyAsync("idempotent-settle-key", Arg.Any<CancellationToken>())
            .Returns(existingMovement);

        var handler = new RecordLeaveSettlementCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new RecordLeaveSettlementCommand(
                new RecordSettlementRequest($"enc-{_staffId}", 2026, 5m, "Prior Settle")
            )
            {
                IdempotencyKey = "idempotent-settle-key",
            },
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SettlementMovementId.Should().Be($"enc-{existingMovement.Id}");
        balance.UsedDays.Should().Be(1); // Balance was NOT debited again!
    }

    [Fact]
    public async Task ApproveLeave_WhenScheduleReviewRequiredAndNoConfirmedDays_ShouldRejectApproval()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Adel",
            LastName = "Imam",
            EmployeeCode = "EMP-013",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5, // Estimated calendar days at submission
            Status = LeaveRequestStatus.Pending,
            TenantId = _tenantId,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        // Schedule calculator reports ReviewRequired = true (no active schedule assigned)
        var scheduleCalculator = Substitute.For<IScheduleAwareLeaveCalculator>();
        scheduleCalculator
            .CalculateChargeableDaysAsync(
                _staffId,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 8, 5),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ScheduleAwareLeaveCalculationResult(
                    TotalChargeableDays: 0,
                    TotalCalendarDays: 5,
                    RestDaysCount: 0,
                    PublicHolidaysCount: 0,
                    HasScheduleAssigned: false,
                    ScheduleName: null,
                    ReviewRequired: true,
                    ReviewReason: "No active work schedule assigned to employee.",
                    Breakdowns: new List<ScheduleAwareDateBreakdownDto>()
                )
            );

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            scheduleCalculator,
            scopeResolver: _scopeResolver
        );

        // Act: Attempt to approve without confirmed working days
        var result = await handler.Handle(
            new ApproveLeaveRequestCommand(
                $"enc-{requestId}",
                new ApproveLeaveRequestRequest("Manager Approval")
            ),
            CancellationToken.None
        );

        // Assert: Must reject and NOT silently consume calendar days!
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("ScheduleReviewRequired");
        result.Error.Message.Should().Contain("ConfirmedTotalDays");
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Pending);
    }

    [Fact]
    public async Task ApproveLeave_WhenScheduleReviewRequiredAndConfirmedDaysProvided_ShouldDebitConfirmedWorkingDays()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Adel",
            LastName = "Imam",
            EmployeeCode = "EMP-013",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5, // Estimated calendar days
            Status = LeaveRequestStatus.Pending,
            TenantId = _tenantId,
        };

        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 0,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);
        _attendanceRepo
            .GetByDateRangeAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<Guid?>(),
                _staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord>());

        var scheduleCalculator = Substitute.For<IScheduleAwareLeaveCalculator>();
        scheduleCalculator
            .CalculateChargeableDaysAsync(
                _staffId,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 8, 5),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ScheduleAwareLeaveCalculationResult(
                    TotalChargeableDays: 0,
                    TotalCalendarDays: 5,
                    RestDaysCount: 0,
                    PublicHolidaysCount: 0,
                    HasScheduleAssigned: false,
                    ScheduleName: null,
                    ReviewRequired: true,
                    ReviewReason: "No active work schedule assigned.",
                    Breakdowns: new List<ScheduleAwareDateBreakdownDto>()
                )
            );

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            scheduleCalculator,
            scopeResolver: _scopeResolver
        );

        // Act: Explicitly confirm 3 chargeable working days
        var result = await handler.Handle(
            new ApproveLeaveRequestCommand(
                $"enc-{requestId}",
                new ApproveLeaveRequestRequest("Confirmed by HR", ConfirmedTotalDays: 3m)
            ),
            CancellationToken.None
        );

        // Assert: Exactly 3 days debited, not 5 calendar days!
        result.IsSuccess.Should().BeTrue();
        leaveRequest.TotalDays.Should().Be(3m);
        balance.UsedDays.Should().Be(3m);
    }

    [Fact]
    public async Task CancelLeave_WhenCancelled_ShouldNotClassifyMissingPunchAsConfirmedAbsence()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tamer",
            LastName = "Hosny",
            EmployeeCode = "EMP-014",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 9, 2),
            TotalDays = 2,
            Status = LeaveRequestStatus.Approved,
            TenantId = _tenantId,
        };

        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 2,
        };

        // Attendance overlay record with no punches
        var onLeaveAttendance = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Date = new DateOnly(2026, 9, 1),
            Status = AttendanceStatus.OnLeave,
            LeaveRequestId = requestId,
            IsConfirmedAbsence = false,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);
        _attendanceRepo
            .GetByDateRangeAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<Guid?>(),
                _staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord> { onLeaveAttendance });

        var handler = new CancelLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new CancelLeaveRequestCommand(
                $"enc-{requestId}",
                new CancelLeaveRequestRequest("Employee requested cancellation")
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        onLeaveAttendance.LeaveRequestId.Should().BeNull();
        onLeaveAttendance.IsConfirmedAbsence.Should().BeFalse(); // MUST NOT BE CONFIRMED ABSENCE!
        onLeaveAttendance.Status.Should().Be(AttendanceStatus.Incomplete);
        balance.UsedDays.Should().Be(0m); // Balance refunded
    }

    [Fact]
    public async Task CancelLeave_WhenRealPunchesExist_ShouldPreservePunchesAndSetPresent()
    {
        // Arrange
        var requestId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tamer",
            LastName = "Hosny",
            EmployeeCode = "EMP-014",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 9, 1),
            TotalDays = 1,
            Status = LeaveRequestStatus.Approved,
            TenantId = _tenantId,
        };

        var balance = new LeaveBalance
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 1,
        };

        // Attendance record with REAL biometric punches!
        var inTime = new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);
        var outTime = new DateTimeOffset(2026, 9, 1, 17, 0, 0, TimeSpan.Zero);
        var punchedAttendance = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Date = new DateOnly(2026, 9, 1),
            CheckInTime = inTime,
            CheckOutTime = outTime,
            TotalWorkedHours = 8m,
            Status = AttendanceStatus.OnLeave,
            LeaveRequestId = requestId,
            IsConfirmedAbsence = false,
        };

        _requestRepo.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);
        _attendanceRepo
            .GetByDateRangeAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                Arg.Any<Guid?>(),
                _staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord> { punchedAttendance });

        var handler = new CancelLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _balanceRepo,
            _movementRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            _attendanceRepo,
            _scopeResolver
        );

        // Act
        var result = await handler.Handle(
            new CancelLeaveRequestCommand(
                $"enc-{requestId}",
                new CancelLeaveRequestRequest("Employee worked and cancelled leave")
            ),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        punchedAttendance.LeaveRequestId.Should().BeNull();
        punchedAttendance.CheckInTime.Should().Be(inTime); // Real punch preserved!
        punchedAttendance.CheckOutTime.Should().Be(outTime); // Real punch preserved!
        punchedAttendance.Status.Should().Be(AttendanceStatus.Present); // Restored to Present!
        punchedAttendance.IsConfirmedAbsence.Should().BeFalse();
    }
}
