using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class WorkScheduleTests
{
    private readonly IWorkScheduleRepository _scheduleRepo =
        Substitute.For<IWorkScheduleRepository>();
    private readonly IShiftTemplateRepository _shiftRepo =
        Substitute.For<IShiftTemplateRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();

    public WorkScheduleTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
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
    }

    [Fact]
    public async Task CreateWorkSchedule_WhenValidStandardOfficeSchedule_ShouldSucceedAndCalculateWeeklyHours()
    {
        _scheduleRepo
            .GetByCodeAsync("SCH-OFFICE-01", _tenantId, Arg.Any<CancellationToken>())
            .Returns((WorkSchedule?)null);

        var handler = new CreateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var days = new List<WorkScheduleDayDto>
        {
            new(0, true, "09:00", "17:00", 60, 0), // Sunday: 8h - 1h = 7h
            new(1, true, "09:00", "17:00", 60, 0), // Monday: 7h
            new(2, true, "09:00", "17:00", 60, 0), // Tuesday: 7h
            new(3, true, "09:00", "17:00", 60, 0), // Wednesday: 7h
            new(4, true, "09:00", "17:00", 60, 0), // Thursday: 7h
            new(5, false, null, null, 0, 0), // Friday: Rest day
            new(6, false, null, null, 0, 0), // Saturday: Rest day
        };

        var command = new CreateWorkScheduleCommand(
            "SCH-OFFICE-01",
            "Standard Egypt Office Schedule",
            "Sunday to Thursday 9am-5pm with 1h lunch",
            15,
            15,
            days
        );

        WorkSchedule? captured = null;
        await _scheduleRepo.AddAsync(
            Arg.Do<WorkSchedule>(x => captured = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Code.Should().Be("SCH-OFFICE-01");
        captured.WeeklyHours.Should().Be(35.00m); // 5 days * 7h = 35.00h
        captured.GraceLateMinutes.Should().Be(15);
        captured.GraceEarlyDepartureMinutes.Should().Be(15);
        captured.Days.Should().HaveCount(7);
        captured.Days.Count(d => d.IsWorkingDay).Should().Be(5);
        captured.Days.First(d => d.DayOfWeek == DayOfWeek.Sunday).ExpectedHours.Should().Be(7.00m);
        captured.Days.First(d => d.DayOfWeek == DayOfWeek.Friday).ExpectedHours.Should().Be(0m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkSchedule_WhenDifferingDayHours_ShouldSucceedAndSumCorrectly()
    {
        _scheduleRepo
            .GetByCodeAsync("SCH-VARIABLE-01", _tenantId, Arg.Any<CancellationToken>())
            .Returns((WorkSchedule?)null);

        var handler = new CreateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var days = new List<WorkScheduleDayDto>
        {
            new(0, true, "08:00", "17:00", 60, 0), // Sun: 9h - 1h = 8h
            new(1, true, "08:00", "17:00", 60, 0), // Mon: 8h
            new(2, true, "08:00", "17:00", 60, 0), // Tue: 8h
            new(3, true, "08:00", "17:00", 60, 0), // Wed: 8h
            new(4, true, "08:00", "14:00", 0, 0), // Thu (short day): 6h - 0 = 6h
            new(5, false, null, null, 0, 0), // Fri: Rest
            new(6, false, null, null, 0, 0), // Sat: Rest
        };

        var command = new CreateWorkScheduleCommand(
            "SCH-VARIABLE-01",
            "Variable Weekly Schedule",
            "Short Thursdays",
            10,
            10,
            days
        );

        WorkSchedule? captured = null;
        await _scheduleRepo.AddAsync(
            Arg.Do<WorkSchedule>(x => captured = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.WeeklyHours.Should().Be(38.00m); // 4*8 + 6 = 38h
    }

    [Fact]
    public async Task CreateWorkSchedule_WhenBreakExceedsOrEqualsWorkingInterval_ShouldFailValidation()
    {
        _scheduleRepo
            .GetByCodeAsync("SCH-FAIL", _tenantId, Arg.Any<CancellationToken>())
            .Returns((WorkSchedule?)null);

        var handler = new CreateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var days = new List<WorkScheduleDayDto>
        {
            new(0, true, "09:00", "10:00", 60, 0), // 1 hour work, 60m break -> Break meets/exceeds interval
        };

        var command = new CreateWorkScheduleCommand(
            "SCH-FAIL",
            "Invalid Break",
            null,
            15,
            15,
            days
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("BreakExceedsWorkTime");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkSchedule_WhenDuplicateCodeInSameTenant_ShouldFailAlreadyExists()
    {
        var existing = new WorkSchedule
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "SCH-DUP",
        };
        _scheduleRepo
            .GetByCodeAsync("SCH-DUP", _tenantId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = new CreateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var command = new CreateWorkScheduleCommand(
            "SCH-DUP",
            "Duplicate Schedule",
            null,
            15,
            15,
            new()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task CreateWorkSchedule_WhenOvernightScheduleDay_ShouldHandleMidnightCrossing()
    {
        _scheduleRepo
            .GetByCodeAsync("SCH-OVERNIGHT", _tenantId, Arg.Any<CancellationToken>())
            .Returns((WorkSchedule?)null);

        var handler = new CreateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var days = new List<WorkScheduleDayDto>
        {
            new(0, true, "22:00", "06:00", 60, 0), // 22:00 to 06:00 = 8h gross - 1h break = 7.00h net
        };

        var command = new CreateWorkScheduleCommand(
            "SCH-OVERNIGHT",
            "Night Work",
            null,
            15,
            15,
            days
        );

        WorkSchedule? captured = null;
        await _scheduleRepo.AddAsync(
            Arg.Do<WorkSchedule>(x => captured = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.WeeklyHours.Should().Be(7.00m);
    }

    [Fact]
    public async Task UpdateWorkSchedule_WhenModifyingDays_ShouldRecalculateWeeklyHours()
    {
        var scheduleId = Guid.NewGuid();
        var schedule = new WorkSchedule
        {
            Id = scheduleId,
            TenantId = _tenantId,
            Code = "SCH-EDIT",
            Name = "Initial Name",
            WeeklyHours = 35.00m,
            Days = new List<WorkScheduleDay>
            {
                new()
                {
                    WorkScheduleId = scheduleId,
                    DayOfWeek = DayOfWeek.Sunday,
                    IsWorkingDay = true,
                    StartTime = new TimeSpan(9, 0, 0),
                    EndTime = new TimeSpan(17, 0, 0),
                    BreakMinutes = 60,
                    ExpectedHours = 7.00m,
                },
            },
        };

        _scheduleRepo
            .GetByIdWithDaysAsync(scheduleId, Arg.Any<CancellationToken>())
            .Returns(schedule);

        var handler = new UpdateWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var updatedDays = new List<WorkScheduleDayDto>
        {
            new(0, true, "08:00", "18:00", 60, 0), // 10h - 1h = 9.00h
            new(1, true, "08:00", "18:00", 60, 0), // 9.00h -> total 18.00h
        };

        var command = new UpdateWorkScheduleCommand(
            $"enc-{scheduleId}",
            "Updated Schedule Name",
            "Updated Description",
            true,
            20,
            20,
            updatedDays
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        schedule.Name.Should().Be("Updated Schedule Name");
        schedule.WeeklyHours.Should().Be(18.00m);
        schedule.GraceLateMinutes.Should().Be(20);
        schedule.Days.Should().HaveCount(2);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteWorkSchedule_WhenValid_ShouldCallDelete()
    {
        var scheduleId = Guid.NewGuid();
        var schedule = new WorkSchedule
        {
            Id = scheduleId,
            TenantId = _tenantId,
            Code = "SCH-DEL",
        };
        _scheduleRepo.GetByIdAsync(scheduleId, Arg.Any<CancellationToken>()).Returns(schedule);

        var handler = new DeleteWorkScheduleCommandHandler(
            _scheduleRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new DeleteWorkScheduleCommand($"enc-{scheduleId}"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _scheduleRepo.Received(1).Delete(schedule);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Shift Template Tests ──────────────────────────────────────────

    [Fact]
    public async Task CreateShiftTemplate_WhenNormalDayShift_ShouldComputeCorrectDurationAndFlags()
    {
        _shiftRepo
            .GetByCodeAsync("SFT-MORNING", _tenantId, Arg.Any<CancellationToken>())
            .Returns((ShiftTemplate?)null);

        var handler = new CreateShiftTemplateCommandHandler(
            _shiftRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var command = new CreateShiftTemplateCommand(
            "SFT-MORNING",
            "Morning Shift",
            "Regular 8:30am to 5:00pm",
            "08:30",
            "17:00",
            30, // 8.5h - 0.5h = 8.00h
            15,
            15
        );

        ShiftTemplate? captured = null;
        await _shiftRepo.AddAsync(
            Arg.Do<ShiftTemplate>(x => captured = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.IsOvernight.Should().BeFalse();
        captured.DurationHours.Should().Be(8.00m);
        captured.StartTime.Should().Be(new TimeSpan(8, 30, 0));
        captured.EndTime.Should().Be(new TimeSpan(17, 0, 0));
        captured.GraceLateMinutes.Should().Be(15);
    }

    [Fact]
    public async Task CreateShiftTemplate_WhenOvernightShift_ShouldInferOvernightAndComputeHoursCorrectly()
    {
        _shiftRepo
            .GetByCodeAsync("SFT-NIGHT", _tenantId, Arg.Any<CancellationToken>())
            .Returns((ShiftTemplate?)null);

        var handler = new CreateShiftTemplateCommandHandler(
            _shiftRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        // 22:00 to 06:00 next day = 8h gross - 60m break = 7.00h net
        var command = new CreateShiftTemplateCommand(
            "SFT-NIGHT",
            "Night Shift",
            "Overnight 22:00 to 06:00 (+1)",
            "22:00",
            "06:00",
            60,
            15,
            15
        );

        ShiftTemplate? captured = null;
        await _shiftRepo.AddAsync(
            Arg.Do<ShiftTemplate>(x => captured = x),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.IsOvernight.Should().BeTrue();
        captured.DurationHours.Should().Be(7.00m);
        captured.DurationHours.Should().BeGreaterThan(0m);
    }

    [Fact]
    public async Task CreateShiftTemplate_WhenBreakExceedsDuration_ShouldFail()
    {
        _shiftRepo
            .GetByCodeAsync("SFT-INVALID", _tenantId, Arg.Any<CancellationToken>())
            .Returns((ShiftTemplate?)null);

        var handler = new CreateShiftTemplateCommandHandler(
            _shiftRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        // 08:00 to 12:00 = 4h (240m), break = 240m -> fails
        var command = new CreateShiftTemplateCommand(
            "SFT-INVALID",
            "Invalid Shift",
            null,
            "08:00",
            "12:00",
            240,
            15,
            15
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("BreakExceedsShift");
    }

    [Fact]
    public async Task UpdateShiftTemplate_ShouldRecalculateDurationAndOvernight()
    {
        var shiftId = Guid.NewGuid();
        var shift = new ShiftTemplate
        {
            Id = shiftId,
            TenantId = _tenantId,
            Code = "SFT-UPDATE",
            Name = "Initial",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            BreakMinutes = 60,
            DurationHours = 7.00m,
            IsOvernight = false,
        };

        _shiftRepo.GetByIdAsync(shiftId, Arg.Any<CancellationToken>()).Returns(shift);

        var handler = new UpdateShiftTemplateCommandHandler(
            _shiftRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        // Update to overnight 23:00 to 07:00 with 30m break = 8h gross - 0.5h = 7.50h
        var command = new UpdateShiftTemplateCommand(
            $"enc-{shiftId}",
            "Updated Overnight Shift",
            "Now an overnight shift",
            "23:00",
            "07:00",
            30,
            10,
            10,
            true
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        shift.Name.Should().Be("Updated Overnight Shift");
        shift.IsOvernight.Should().BeTrue();
        shift.DurationHours.Should().Be(7.50m);
        shift.GraceLateMinutes.Should().Be(10);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteShiftTemplate_ShouldCallDelete()
    {
        var shiftId = Guid.NewGuid();
        var shift = new ShiftTemplate
        {
            Id = shiftId,
            TenantId = _tenantId,
            Code = "SFT-DEL",
        };
        _shiftRepo.GetByIdAsync(shiftId, Arg.Any<CancellationToken>()).Returns(shift);

        var handler = new DeleteShiftTemplateCommandHandler(
            _shiftRepo,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new DeleteShiftTemplateCommand($"enc-{shiftId}"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _shiftRepo.Received(1).Delete(shift);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
