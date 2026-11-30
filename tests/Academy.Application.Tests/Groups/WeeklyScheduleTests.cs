using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Groups;

public class WeeklyScheduleTests
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository = Substitute.For<
        IAcademyRepository<TrainingGroup>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IBranchOperationsReader _branchReader =
        Substitute.For<IBranchOperationsReader>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();

    public WeeklyScheduleTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            NameEn = "Football U12 Term 1",
            NameAr = "كرة القدم تحت 12",
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var branchSummary = new BranchOperationsSummary(
            _branchId,
            _tenantId,
            "Main Branch",
            "Asia/Riyadh"
        );
        _branchReader
            .GetActiveByIdAsync(_tenantId, _branchId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(branchSummary));
    }

    [Fact]
    public void Formatter_Generates_Localized_Descriptions_Correctly()
    {
        var days = new[] { 1, 3 }; // Mon, Wed
        var en = WeeklyScheduleFormatter.FormatEn(days, "16:00", "17:30", "Asia/Riyadh");
        var ar = WeeklyScheduleFormatter.FormatAr(days, "16:00", "17:30", "Asia/Riyadh");

        en.Should().Be("Monday, Wednesday 16:00 - 17:30 (Asia/Riyadh)");
        ar.Should().Be("الإثنين، الأربعاء 16:00 - 17:30 (Asia/Riyadh)");
    }

    [Fact]
    public void Formatter_Validates_End_Time_After_Start_Time()
    {
        var valid = WeeklyScheduleFormatter.IsValidTimeRange("16:00", "17:30", out var errValid);
        valid.Should().BeTrue();
        errValid.Should().BeEmpty();

        var invalidInverted = WeeklyScheduleFormatter.IsValidTimeRange(
            "18:00",
            "16:00",
            out var errInverted
        );
        invalidInverted.Should().BeFalse();
        errInverted.Should().Contain("End time must be after start time");

        var invalidEqual = WeeklyScheduleFormatter.IsValidTimeRange(
            "16:00",
            "16:00",
            out var errEqual
        );
        invalidEqual.Should().BeFalse();
        errEqual.Should().Contain("End time must be after start time");
    }

    [Fact]
    public async Task CreateGroup_With_Structured_Schedule_AutoGenerates_Descriptions_And_Persists()
    {
        var handler = new CreateTrainingGroupCommandHandler(
            _groupRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _branchReader,
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateTrainingGroupCommand(
            OfferingId: _offeringId,
            NameEn: "U12 Elite Squad",
            NameAr: "فريق النخبة تحت 12",
            Code: "U12-ELITE",
            MaxCapacity: 20,
            MinCapacity: 5,
            ScheduleDaysOfWeek: new[] { 1, 3 },
            ScheduleStartTime: "16:00",
            ScheduleEndTime: "17:30"
        );

        TrainingGroup? savedGroup = null;
        await _groupRepository.AddAsync(
            Arg.Do<TrainingGroup>(g => savedGroup = g),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result
            .Value.ScheduleDescriptionEn.Should()
            .Be("Monday, Wednesday 16:00 - 17:30 (Asia/Riyadh)");
        result
            .Value.ScheduleDescriptionAr.Should()
            .Be("الإثنين، الأربعاء 16:00 - 17:30 (Asia/Riyadh)");
        result.Value.ScheduleDaysOfWeek.Should().ContainInOrder(1, 3);
        result.Value.ScheduleStartTime.Should().Be("16:00");
        result.Value.ScheduleEndTime.Should().Be("17:30");
        result.Value.ScheduleTimeZoneId.Should().Be("Asia/Riyadh");

        savedGroup.Should().NotBeNull();
        savedGroup!.ScheduleDaysOfWeek.Should().Be("1,3");
        savedGroup.ScheduleStartTime.Should().Be("16:00");
        savedGroup.ScheduleEndTime.Should().Be("17:30");
        savedGroup.ScheduleTimeZoneId.Should().Be("Asia/Riyadh");
    }

    [Fact]
    public async Task CreateGroup_Rejects_Invalid_Time_Range()
    {
        var handler = new CreateTrainingGroupCommandHandler(
            _groupRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _branchReader,
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateTrainingGroupCommand(
            OfferingId: _offeringId,
            NameEn: "Invalid Time Squad",
            NameAr: "فريق وقت خاطئ",
            Code: "INV-TIME",
            MaxCapacity: 20,
            MinCapacity: 5,
            ScheduleDaysOfWeek: new[] { 0, 2 },
            ScheduleStartTime: "18:00",
            ScheduleEndTime: "16:00"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Contain("End time must be after start time");
    }

    [Fact]
    public async Task CreateGroup_Preserves_Manual_Descriptions_When_Structured_Schedule_Omitted()
    {
        var handler = new CreateTrainingGroupCommandHandler(
            _groupRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _branchReader,
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateTrainingGroupCommand(
            OfferingId: _offeringId,
            NameEn: "Manual Sched Squad",
            NameAr: "فريق جدول يدوي",
            Code: "MAN-SCHED",
            MaxCapacity: 20,
            MinCapacity: 5,
            ScheduleDescriptionEn: "Custom Weekday Schedule 5pm",
            ScheduleDescriptionAr: "جدول مخصص 5 مساء"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ScheduleDescriptionEn.Should().Be("Custom Weekday Schedule 5pm");
        result.Value.ScheduleDescriptionAr.Should().Be("جدول مخصص 5 مساء");
        result.Value.ScheduleDaysOfWeek.Should().BeNull();
        result.Value.ScheduleStartTime.Should().BeNull();
    }

    [Fact]
    public async Task UpdateGroup_Updates_Structured_Schedule_And_Regenerates_Descriptions()
    {
        var groupId = Guid.NewGuid();
        var existing = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Old Squad Name",
            NameAr = "اسم قديم",
            MinCapacity = 5,
            MaxCapacity = 20,
            Status = TrainingGroupStatus.Active,
            ScheduleDescriptionEn = "Legacy Description",
            ScheduleDescriptionAr = "وصف قديم",
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateTrainingGroupCommandHandler(
            _groupRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _branchReader,
            AcademyTestDoubles.AllowAllBranches()
        );

        var updateCommand = new UpdateTrainingGroupCommand(
            Id: groupId,
            NameEn: "Updated Squad Name",
            NameAr: "اسم محدث",
            Code: "UPD-1",
            MinCapacity: 6,
            MaxCapacity: 22,
            Status: TrainingGroupStatus.Active,
            ScheduleDaysOfWeek: new[] { 2, 4 }, // Tue, Thu
            ScheduleStartTime: "17:00",
            ScheduleEndTime: "18:30"
        );

        var result = await handler.Handle(updateCommand, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result
            .Value.ScheduleDescriptionEn.Should()
            .Be("Tuesday, Thursday 17:00 - 18:30 (Asia/Riyadh)");
        result
            .Value.ScheduleDescriptionAr.Should()
            .Be("الثلاثاء، الخميس 17:00 - 18:30 (Asia/Riyadh)");
        result.Value.ScheduleDaysOfWeek.Should().ContainInOrder(2, 4);
        result.Value.ScheduleStartTime.Should().Be("17:00");
        result.Value.ScheduleEndTime.Should().Be("18:30");

        existing.ScheduleDaysOfWeek.Should().Be("2,4");
        existing.ScheduleStartTime.Should().Be("17:00");
        existing.ScheduleEndTime.Should().Be("18:30");
        existing.ScheduleTimeZoneId.Should().Be("Asia/Riyadh");
    }
}
