using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class AttendancePolicyAndReportTests
{
    private readonly IAttendanceRecordRepository _attendanceRepo =
        Substitute.For<IAttendanceRecordRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo =
        Substitute.For<IStaffScheduleAssignmentRepository>();
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo =
        Substitute.For<IStaffShiftAssignmentRepository>();
    private readonly IShiftTemplateRepository _shiftTemplateRepo =
        Substitute.For<IShiftTemplateRepository>();
    private readonly IWorkScheduleRepository _workScheduleRepo =
        Substitute.For<IWorkScheduleRepository>();
    private readonly IAttendanceRecordCorrectionRepository _correctionRepo =
        Substitute.For<IAttendanceRecordCorrectionRepository>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _shiftId = Guid.NewGuid();
    private readonly Guid _scheduleId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    private readonly ShiftTemplate _morningShift;
    private readonly WorkSchedule _standardSchedule;

    public AttendancePolicyAndReportTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.Username.Returns("supervisor.admin");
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
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                return s.StartsWith("enc-") && Guid.TryParse(s[4..], out var g) ? g : (Guid?)null;
            });

        _morningShift = new ShiftTemplate
        {
            Id = _shiftId,
            TenantId = _tenantId,
            Code = "SH-0816",
            Name = "Morning 8 to 4",
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(16, 0, 0),
            DurationHours = 8.0m,
            GraceLateMinutes = 15,
            GraceEarlyDepartureMinutes = 15,
            IsOvernight = false,
            IsActive = true,
        };

        _standardSchedule = new WorkSchedule
        {
            Id = _scheduleId,
            TenantId = _tenantId,
            Code = "SCH-STANDARD",
            Name = "Standard 40h Schedule",
            WeeklyHours = 40.0m,
            GraceLateMinutes = 15,
            GraceEarlyDepartureMinutes = 15,
            IsActive = true,
            Days = new List<WorkScheduleDay>
            {
                new()
                {
                    DayOfWeek = DayOfWeek.Monday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    ExpectedHours = 8m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Tuesday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    ExpectedHours = 8m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Wednesday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    ExpectedHours = 8m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Thursday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    ExpectedHours = 8m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Friday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    ExpectedHours = 8m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Saturday,
                    IsWorkingDay = false,
                    ExpectedHours = 0m,
                },
                new()
                {
                    DayOfWeek = DayOfWeek.Sunday,
                    IsWorkingDay = false,
                    ExpectedHours = 0m,
                },
            },
        };

        _staffRepo
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = _staffMemberId,
                    TenantId = _tenantId,
                    FirstName = "Fatima",
                    LastName = "Ali",
                    EmployeeCode = "EMP-000042",
                    IsActive = true,
                }
            );

        _shiftTemplateRepo
            .GetByIdAsync(_shiftId, Arg.Any<CancellationToken>())
            .Returns(_morningShift);

        _workScheduleRepo
            .GetByIdAsync(_scheduleId, Arg.Any<CancellationToken>())
            .Returns(_standardSchedule);
    }

    [Fact]
    public void AttendancePolicyCalculator_WhenLateWithinGrace_ShouldSetLateMinutesAndFlagWithinGrace()
    {
        // Scheduled: 08:00 to 16:00, GraceLate = 15 mins
        // Actual CheckIn: 08:10 (+10 min)
        var record = new AttendanceRecord
        {
            Date = new DateOnly(2026, 11, 2), // Monday
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 10, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 16, 0, 0, TimeSpan.Zero),
            ShiftTemplateId = _shiftId,
        };

        AttendancePolicyCalculator.ApplyPolicy(record, _morningShift, null);

        record.LateMinutes.Should().Be(10);
        record.IsLateWithinGrace.Should().BeTrue();
        record.IsLateExceedingGrace.Should().BeFalse();
        record.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void AttendancePolicyCalculator_WhenLateExceedingGrace_ShouldFlagExceedingGrace()
    {
        // Scheduled: 08:00, GraceLate = 15 mins
        // Actual CheckIn: 08:35 (+35 min)
        var record = new AttendanceRecord
        {
            Date = new DateOnly(2026, 11, 2),
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 35, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 16, 0, 0, TimeSpan.Zero),
            ShiftTemplateId = _shiftId,
        };

        AttendancePolicyCalculator.ApplyPolicy(record, _morningShift, null);

        record.LateMinutes.Should().Be(35);
        record.IsLateWithinGrace.Should().BeFalse();
        record.IsLateExceedingGrace.Should().BeTrue();
    }

    [Fact]
    public void AttendancePolicyCalculator_EarlyDeparture_ShouldEvaluateWithinVsExceedingGrace()
    {
        // Scheduled End: 16:00, GraceEarly = 15 mins
        // Case 1: Depart at 15:50 (10 min early -> within grace)
        var record1 = new AttendanceRecord
        {
            Date = new DateOnly(2026, 11, 2),
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 15, 50, 0, TimeSpan.Zero),
        };
        AttendancePolicyCalculator.ApplyPolicy(record1, _morningShift, null);

        record1.EarlyDepartureMinutes.Should().Be(10);
        record1.IsEarlyDepartureWithinGrace.Should().BeTrue();
        record1.IsEarlyDepartureExceedingGrace.Should().BeFalse();

        // Case 2: Depart at 15:30 (30 min early -> exceeds grace)
        var record2 = new AttendanceRecord
        {
            Date = new DateOnly(2026, 11, 2),
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 15, 30, 0, TimeSpan.Zero),
        };
        AttendancePolicyCalculator.ApplyPolicy(record2, _morningShift, null);

        record2.EarlyDepartureMinutes.Should().Be(30);
        record2.IsEarlyDepartureWithinGrace.Should().BeFalse();
        record2.IsEarlyDepartureExceedingGrace.Should().BeTrue();
    }

    [Fact]
    public void AttendancePolicyCalculator_Overtime_ShouldRecordAdditionalMinutesSeparatelyFromApproval()
    {
        // Expected Duration = 8.0h. Actual: 08:00 to 18:30 (10.5h) -> 2.5h overtime (150 mins)
        var record = new AttendanceRecord
        {
            Date = new DateOnly(2026, 11, 2),
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 18, 30, 0, TimeSpan.Zero),
        };

        AttendancePolicyCalculator.ApplyPolicy(record, _morningShift, null);

        record.TotalWorkedHours.Should().Be(10.5m);
        record.RecordedOvertimeMinutes.Should().Be(150);
        record.ApprovedOvertimeMinutes.Should().Be(0);
        record.IsOvertimeApproved.Should().BeFalse();
    }

    [Fact]
    public async Task ApproveOvertimeCommand_WhenValid_ShouldAuthorizeMinutesAndRecordActor()
    {
        var recordId = Guid.NewGuid();
        var record = new AttendanceRecord
        {
            Id = recordId,
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            Date = new DateOnly(2026, 11, 2),
            TotalWorkedHours = 10.5m,
            RecordedOvertimeMinutes = 150,
            IsOvertimeApproved = false,
        };

        _attendanceRepo.GetByIdAsync(recordId, Arg.Any<CancellationToken>()).Returns(record);

        var handler = new ApproveOvertimeCommandHandler(
            _attendanceRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _staffRepo,
            _scopeResolver
        );
        var command = new ApproveOvertimeCommand(
            $"enc-{recordId}",
            new ApproveOvertimeRequest(120, "Authorized by supervisor for inventory audit")
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        record.ApprovedOvertimeMinutes.Should().Be(120);
        record.IsOvertimeApproved.Should().BeTrue();
        record.OvertimeApprovedByUserId.Should().Be(_userId);
        record.OvertimeApprovalNotes.Should().Be("Authorized by supervisor for inventory audit");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveOvertimeCommand_WhenExceedingRecorded_ShouldFailValidation()
    {
        var recordId = Guid.NewGuid();
        var record = new AttendanceRecord
        {
            Id = recordId,
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            Date = new DateOnly(2026, 11, 2),
            RecordedOvertimeMinutes = 60,
        };

        _attendanceRepo.GetByIdAsync(recordId, Arg.Any<CancellationToken>()).Returns(record);

        var handler = new ApproveOvertimeCommandHandler(
            _attendanceRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _staffRepo,
            _scopeResolver
        );
        var command = new ApproveOvertimeCommand(
            $"enc-{recordId}",
            new ApproveOvertimeRequest(90, "Exceeding request")
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("ExceedsRecorded");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitAttendanceCorrectionCommand_ShouldCreateAuditedCorrectionAndRetainPreviousValues()
    {
        var recordId = Guid.NewGuid();
        var record = new AttendanceRecord
        {
            Id = recordId,
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            Date = new DateOnly(2026, 11, 2),
            CheckInTime = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero),
            TotalWorkedHours = 4.0m,
            ShiftTemplateId = _shiftId,
            ShiftTemplate = _morningShift,
            IsManuallyCorrected = false,
        };

        _attendanceRepo
            .GetByIdWithDetailsAsync(recordId, Arg.Any<CancellationToken>())
            .Returns(record);

        var handler = new SubmitAttendanceCorrectionCommandHandler(
            _attendanceRepo,
            _shiftTemplateRepo,
            _workScheduleRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _staffRepo,
            _scopeResolver
        );

        var newCheckOut = new DateTimeOffset(2026, 11, 2, 16, 0, 0, TimeSpan.Zero);
        var command = new SubmitAttendanceCorrectionCommand(
            $"enc-{recordId}",
            new SubmitAttendanceCorrectionRequest(
                record.CheckInTime,
                newCheckOut,
                "Forgot to badge out at 16:00"
            )
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        record.CheckOutTime.Should().Be(newCheckOut);
        record.TotalWorkedHours.Should().Be(8.0m);
        record.IsManuallyCorrected.Should().BeTrue();
        record.Corrections.Should().HaveCount(1);

        var log = record.Corrections.First();
        log.PreviousCheckOutTime.Should()
            .Be(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero));
        log.NewCheckOutTime.Should().Be(newCheckOut);
        log.PreviousWorkedHours.Should().Be(4.0m);
        log.NewWorkedHours.Should().Be(8.0m);
        log.Reason.Should().Be("Forgot to badge out at 16:00");
        log.CorrectedByUserId.Should().Be(_userId);
        log.CorrectedByUserName.Should().Be("supervisor.admin");

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmAbsenceCommand_WhenScheduledWorkday_ShouldMarkConfirmedAbsence()
    {
        var testDate = new DateOnly(2026, 11, 2); // Monday

        // Shift assigned on Monday
        _shiftAssignmentRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, testDate, Arg.Any<CancellationToken>())
            .Returns(
                new StaffShiftAssignment
                {
                    StaffMemberId = _staffMemberId,
                    Date = testDate,
                    ShiftTemplateId = _shiftId,
                    ShiftTemplate = _morningShift,
                }
            );

        _attendanceRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, testDate, Arg.Any<CancellationToken>())
            .Returns((AttendanceRecord?)null);

        var handler = new ConfirmAbsenceCommandHandler(
            _staffRepo,
            _attendanceRepo,
            _scheduleAssignmentRepo,
            _shiftAssignmentRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new ConfirmAbsenceCommand(
            new ConfirmAbsenceRequest($"enc-{_staffMemberId}", testDate, "Unscheduled sick day")
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _attendanceRepo
            .Received(1)
            .AddAsync(
                Arg.Is<AttendanceRecord>(r =>
                    r.StaffMemberId == _staffMemberId
                    && r.Date == testDate
                    && r.IsConfirmedAbsence
                    && r.ConfirmedAbsenceReason == "Unscheduled sick day"
                    && r.ConfirmedAbsenceByUserId == _userId
                    && r.Status == AttendanceStatus.Absent
                    && r.TotalWorkedHours == 0
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmAbsenceCommand_WhenNotScheduledWorkday_ShouldFailValidation()
    {
        var testDate = new DateOnly(2026, 11, 8); // Sunday (Rest day)

        _shiftAssignmentRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, testDate, Arg.Any<CancellationToken>())
            .Returns((StaffShiftAssignment?)null);

        _scheduleAssignmentRepo
            .GetPrimaryForDateAsync(_staffMemberId, testDate, Arg.Any<CancellationToken>())
            .Returns(
                new StaffScheduleAssignment
                {
                    StaffMemberId = _staffMemberId,
                    WorkScheduleId = _scheduleId,
                    WorkSchedule = _standardSchedule,
                    IsPrimary = true,
                }
            );

        var handler = new ConfirmAbsenceCommandHandler(
            _staffRepo,
            _attendanceRepo,
            _scheduleAssignmentRepo,
            _shiftAssignmentRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new ConfirmAbsenceCommand(
            new ConfirmAbsenceRequest($"enc-{_staffMemberId}", testDate, "Absence on rest day")
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NotScheduledWorkday");
        await _attendanceRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AttendanceRecord>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetPeriodAttendanceSummaryQuery_ShouldAggregateVarianceDaysAndOvertimeCorrectly()
    {
        var startDate = new DateOnly(2026, 11, 2); // Monday
        var endDate = new DateOnly(2026, 11, 6); // Friday (5 working days, 40 hours)

        var staff = new StaffMember
        {
            Id = _staffMemberId,
            TenantId = _tenantId,
            FirstName = "Mariam",
            LastName = "Khalid",
            EmployeeCode = "EMP-000088",
            IsActive = true,
        };

        _staffRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<StaffMember, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<StaffMember> { staff });

        // Assigned to 40h standard schedule
        _scheduleAssignmentRepo
            .GetByStaffMemberIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new List<StaffScheduleAssignment>
                {
                    new()
                    {
                        StaffMemberId = _staffMemberId,
                        WorkScheduleId = _scheduleId,
                        WorkSchedule = _standardSchedule,
                        EffectiveStartDate = new DateOnly(2026, 1, 1),
                        IsPrimary = true,
                    },
                }
            );

        _shiftAssignmentRepo
            .GetByStaffMemberAndDateRangeAsync(
                _staffMemberId,
                startDate,
                endDate,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<StaffShiftAssignment>());

        // 3 days present (8h, 8h, 9h with 60m overtime and 20m late), 1 incomplete day, 1 confirmed absence
        var records = new List<AttendanceRecord>
        {
            new()
            {
                TenantId = _tenantId,
                StaffMemberId = _staffMemberId,
                Date = new DateOnly(2026, 11, 2),
                TotalWorkedHours = 8.0m,
                Status = AttendanceStatus.Present,
            },
            new()
            {
                TenantId = _tenantId,
                StaffMemberId = _staffMemberId,
                Date = new DateOnly(2026, 11, 3),
                TotalWorkedHours = 8.0m,
                Status = AttendanceStatus.Present,
            },
            new()
            {
                TenantId = _tenantId,
                StaffMemberId = _staffMemberId,
                Date = new DateOnly(2026, 11, 4),
                TotalWorkedHours = 9.0m,
                Status = AttendanceStatus.Present,
                LateMinutes = 20,
                RecordedOvertimeMinutes = 60,
                ApprovedOvertimeMinutes = 60,
                IsOvertimeApproved = true,
            },
            new()
            {
                TenantId = _tenantId,
                StaffMemberId = _staffMemberId,
                Date = new DateOnly(2026, 11, 5),
                TotalWorkedHours = 0m,
                Status = AttendanceStatus.Incomplete,
            },
            new()
            {
                TenantId = _tenantId,
                StaffMemberId = _staffMemberId,
                Date = new DateOnly(2026, 11, 6),
                TotalWorkedHours = 0m,
                Status = AttendanceStatus.Absent,
                IsConfirmedAbsence = true,
                ConfirmedAbsenceReason = "Approved family emergency",
            },
        };

        _attendanceRepo
            .GetByDateRangeAsync(startDate, endDate, null, null, Arg.Any<CancellationToken>())
            .Returns(records);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetPeriodAttendanceSummaryQueryHandler(
            _staffRepo,
            _attendanceRepo,
            _scheduleAssignmentRepo,
            _shiftAssignmentRepo,
            _currentUser,
            _idEncryption,
            scopeResolver
        );

        var query = new GetPeriodAttendanceSummaryQuery(startDate, endDate);
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var report = result.Value;
        report.TotalStaffCount.Should().Be(1);
        report.TotalHoursWorked.Should().Be(25.0m);
        report.TotalHoursExpected.Should().Be(40.0m);
        report.TotalHoursVariance.Should().Be(-15.0m);
        report.TotalOvertimeMinutesRecorded.Should().Be(60);
        report.TotalOvertimeMinutesApproved.Should().Be(60);

        var summary = report.Summaries.First();
        summary.ScheduledDaysCount.Should().Be(5);
        summary.PresentDaysCount.Should().Be(3);
        summary.LateDaysCount.Should().Be(1);
        summary.IncompleteDaysCount.Should().Be(1);
        summary.ConfirmedAbsenceDaysCount.Should().Be(1);
        summary.ReviewRequiredCount.Should().Be(1);
    }
}
