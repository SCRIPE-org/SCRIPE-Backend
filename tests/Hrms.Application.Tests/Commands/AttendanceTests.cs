using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class AttendanceTests
{
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo =
        Substitute.For<IStaffScheduleAssignmentRepository>();
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo =
        Substitute.For<IStaffShiftAssignmentRepository>();
    private readonly IAttendanceRecordRepository _attendanceRepo =
        Substitute.For<IAttendanceRecordRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly IWorkScheduleRepository _workScheduleRepo =
        Substitute.For<IWorkScheduleRepository>();
    private readonly IShiftTemplateRepository _shiftTemplateRepo =
        Substitute.For<IShiftTemplateRepository>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _scheduleId = Guid.NewGuid();
    private readonly Guid _shiftId = Guid.NewGuid();

    public AttendanceTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == _tenantId);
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
                var token = ci.Arg<string>();
                if (
                    !string.IsNullOrWhiteSpace(token)
                    && token.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(token[4..], out var parsed)
                )
                    return parsed;
                return (Guid?)null;
            });

        _staffRepo
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = _staffMemberId,
                    TenantId = _tenantId,
                    FirstName = "Ahmed",
                    LastName = "Hassan",
                    EmployeeCode = "EMP-000001",
                    IsActive = true,
                }
            );

        _workScheduleRepo
            .GetByIdAsync(_scheduleId, Arg.Any<CancellationToken>())
            .Returns(
                new WorkSchedule
                {
                    Id = _scheduleId,
                    TenantId = _tenantId,
                    Code = "SCH-STANDARD",
                    Name = "Standard Office Schedule",
                    WeeklyHours = 40m,
                    IsActive = true,
                }
            );

        _shiftTemplateRepo
            .GetByIdAsync(_shiftId, Arg.Any<CancellationToken>())
            .Returns(
                new ShiftTemplate
                {
                    Id = _shiftId,
                    TenantId = _tenantId,
                    Code = "SH-MORNING",
                    Name = "Morning Shift",
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(16, 0, 0),
                    DurationHours = 8m,
                    IsActive = true,
                }
            );
    }

    [Fact]
    public async Task CreateScheduleAssignment_WhenPrimary_ShouldDeactivateOverlappingPrimaryAssignments()
    {
        var existingPrimary = new StaffScheduleAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            WorkScheduleId = Guid.NewGuid(),
            EffectiveStartDate = new DateOnly(2026, 1, 1),
            EffectiveEndDate = null,
            IsPrimary = true,
            IsActive = true,
        };

        _scheduleAssignmentRepo
            .GetByStaffMemberIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new List<StaffScheduleAssignment> { existingPrimary });

        var handler = new CreateScheduleAssignmentCommandHandler(
            _scheduleAssignmentRepo,
            _staffRepo,
            _workScheduleRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new CreateScheduleAssignmentCommand(
            new CreateScheduleAssignmentRequest(
                $"enc-{_staffMemberId}",
                $"enc-{_scheduleId}",
                new DateOnly(2026, 6, 1),
                null,
                IsPrimary: true
            )
        );

        StaffScheduleAssignment? added = null;
        await _scheduleAssignmentRepo.AddAsync(
            Arg.Do<StaffScheduleAssignment>(x => added = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.IsPrimary.Should().BeTrue();
        added.EffectiveStartDate.Should().Be(new DateOnly(2026, 6, 1));

        existingPrimary.EffectiveEndDate.Should().Be(new DateOnly(2026, 5, 31));
    }

    [Fact]
    public async Task CreateShiftAssignment_WhenConflictExistsOnSameDate_ShouldReturnConflictError()
    {
        var date = new DateOnly(2026, 6, 10);
        var existingShift = new StaffShiftAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            ShiftTemplateId = _shiftId,
            Date = date,
        };

        _shiftAssignmentRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, date, Arg.Any<CancellationToken>())
            .Returns(existingShift);

        var handler = new CreateShiftAssignmentCommandHandler(
            _shiftAssignmentRepo,
            _staffRepo,
            _shiftTemplateRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new CreateShiftAssignmentCommand(
            new CreateShiftAssignmentRequest($"enc-{_staffMemberId}", $"enc-{_shiftId}", date)
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("ShiftAssignmentConflict");
    }

    [Fact]
    public async Task CreateManualAttendancePunch_WhenBothPunchesProvided_ShouldCalculateWorkedHoursAndBePresent()
    {
        var date = new DateOnly(2026, 6, 15);
        var inTime = new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero);
        var outTime = new DateTimeOffset(2026, 6, 15, 17, 30, 0, TimeSpan.Zero); // 8.5 hours

        _attendanceRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, date, Arg.Any<CancellationToken>())
            .Returns((AttendanceRecord?)null);

        var handler = new CreateManualAttendancePunchCommandHandler(
            _attendanceRepo,
            _staffRepo,
            _scheduleAssignmentRepo,
            _shiftTemplateRepo,
            _workScheduleRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new CreateManualAttendancePunchCommand(
            new CreateManualAttendancePunchRequest(
                $"enc-{_staffMemberId}",
                date,
                inTime,
                outTime,
                Notes: "Normal office day"
            )
        );

        AttendanceRecord? added = null;
        await _attendanceRepo.AddAsync(
            Arg.Do<AttendanceRecord>(x => added = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.Status.Should().Be(AttendanceStatus.Present);
        added.TotalWorkedHours.Should().Be(8.5m);
        added.Source.Should().Be(AttendanceSource.Manual);
        added.IsManuallyCorrected.Should().BeTrue();
    }

    [Fact]
    public async Task CreateManualAttendancePunch_WhenOnlyCheckInProvided_ShouldBeIncompleteWithZeroHours()
    {
        var date = new DateOnly(2026, 6, 16);
        var inTime = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero);

        _attendanceRepo
            .GetByStaffMemberAndDateAsync(_staffMemberId, date, Arg.Any<CancellationToken>())
            .Returns((AttendanceRecord?)null);

        var handler = new CreateManualAttendancePunchCommandHandler(
            _attendanceRepo,
            _staffRepo,
            _scheduleAssignmentRepo,
            _shiftTemplateRepo,
            _workScheduleRepo,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var command = new CreateManualAttendancePunchCommand(
            new CreateManualAttendancePunchRequest($"enc-{_staffMemberId}", date, inTime, null)
        );

        AttendanceRecord? added = null;
        await _attendanceRepo.AddAsync(
            Arg.Do<AttendanceRecord>(x => added = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.Status.Should().Be(AttendanceStatus.Incomplete);
        added.TotalWorkedHours.Should().Be(0m);
    }

    [Fact]
    public async Task PreviewAttendanceCsvImport_WithValidAndDuplicateRows_ShouldEvaluateCorrectly()
    {
        await using var db = CreateInMemoryDb();
        db.StaffMembers.Add(
            new StaffMember
            {
                Id = _staffMemberId,
                TenantId = _tenantId,
                FirstName = "Ahmed",
                LastName = "Hassan",
                EmployeeCode = "EMP-000001",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        string csv =
            @"EmployeeCode,Date,CheckInTime,CheckOutTime
EMP-000001,2026-06-01,08:00,16:30
EMP-000001,2026-06-01,08:30,17:00
EMP-000001,2026-06-02,22:00,06:00";

        var service = new HrmsAttendanceBatchPreviewService(
            db,
            new SpreadsheetStreamEngine(),
            _currentUser,
            _idEncryption,
            _scopeResolver
        );

        var result = await service.PreviewCsvAsync(csv, "UTC", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var preview = result.Value;
        preview.TotalRows.Should().Be(3);
        preview.ValidRows.Should().Be(2); // 2026-06-01 (first) and 2026-06-02
        preview.DuplicateRows.Should().Be(1); // 2026-06-01 (second)

        // Cross midnight row: 22:00 to 06:00 is 8 hours
        var crossMidnightRow = preview.Rows.First(r => r.Date == new DateOnly(2026, 6, 2));
        crossMidnightRow.TotalWorkedHours.Should().Be(8.00m);
        crossMidnightRow.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public async Task ImportAttendance_WhenExistingRecordIsManuallyCorrected_ShouldNeverOverwriteEvenInUpsertMode()
    {
        var date = new DateOnly(2026, 06, 01);
        await using var db = CreateInMemoryDb();
        db.StaffMembers.Add(
            new StaffMember
            {
                Id = _staffMemberId,
                TenantId = _tenantId,
                FirstName = "Ahmed",
                LastName = "Hassan",
                EmployeeCode = "EMP-000001",
                IsActive = true,
            }
        );

        var existingManuallyCorrected = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffMemberId,
            Date = date,
            CheckInTime = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 6, 1, 18, 0, 0, TimeSpan.Zero),
            TotalWorkedHours = 9m,
            IsManuallyCorrected = true,
            Status = AttendanceStatus.Present,
        };
        db.AttendanceRecords.Add(existingManuallyCorrected);
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(
            db,
            _currentUser,
            _scopeResolver,
            _idEncryption
        );
        var payload = new DataExchangeRowPayload(
            "Data",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["EmployeeCode"] = "EMP-000001",
                ["Date"] = "2026-06-01",
                ["CheckInTime"] = "08:00",
                ["CheckOutTime"] = "16:00",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );
        var context = new DataExchangeExecutionContext(
            _tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DataExchangeImportMode.Upsert,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "EmployeeCode",
                "Date",
                "CheckInTime",
                "CheckOutTime",
            },
            DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            false,
            "UTC",
            CancellationToken.None
        );

        var chunkResult = await provider.ExecuteChunkAsync([payload], context);

        chunkResult.Outcomes.Should().ContainSingle();
        chunkResult.Outcomes[0].Success.Should().BeFalse();
        chunkResult.Outcomes[0].ErrorCode.Should().Be("MANUALLY_CORRECTED_PROTECTED");

        // Record kept original values
        var reloaded = await db.AttendanceRecords.FindAsync(existingManuallyCorrected.Id);
        reloaded!.TotalWorkedHours.Should().Be(9m);
        reloaded.IsManuallyCorrected.Should().BeTrue();
    }

    [Fact]
    public async Task PreviewAttendanceCsvImport_Rfc4180QuotedAndBidiPayload_ShouldParseSafely()
    {
        await using var db = CreateInMemoryDb();
        db.StaffMembers.Add(
            new StaffMember
            {
                Id = _staffMemberId,
                TenantId = _tenantId,
                FirstName = "Ahmed",
                LastName = "Hassan",
                EmployeeCode = "EMP-000001",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        // RFC-4180 quoted field with embedded comma + BiDi U+202E override characters
        string csv =
            "EmployeeCode,Date,CheckInTime,CheckOutTime,Notes\n"
            + $"\"EMP-000001\",2026-06-03,08:00,16:00,\"\u202EEvening, overtime\"\"approved\"\"\"\n";

        var service = new HrmsAttendanceBatchPreviewService(
            db,
            new SpreadsheetStreamEngine(),
            _currentUser,
            _idEncryption,
            _scopeResolver
        );
        var result = await service.PreviewCsvAsync(csv, "UTC", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalRows.Should().Be(1);
        result.Value.ValidRows.Should().Be(1);
    }

    private PostgreSqlHrmsDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlHrmsDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            _currentUser
        );
    }
}
