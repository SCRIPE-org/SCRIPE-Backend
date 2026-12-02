using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class Phase04Sprint01LeaveBalanceCommandTests
{
    private readonly ILeaveBalanceRepository _balanceRepo = Substitute.For<ILeaveBalanceRepository>();
    private readonly ILeaveBalanceMovementRepository _movementRepo = Substitute.For<ILeaveBalanceMovementRepository>();
    private readonly ILeaveTypeRepository _leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
    private readonly IPublicHolidayRepository _holidayRepo = Substitute.For<IPublicHolidayRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly IStaffPersonalRecordRepository _personalRecordRepo = Substitute.For<IStaffPersonalRecordRepository>();
    private readonly IEgyptAnnualLeaveCalculator _calculator = new EgyptAnnualLeaveCalculator();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _balanceId = Guid.NewGuid();

    public Phase04Sprint01LeaveBalanceCommandTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(ci =>
        {
            var s = ci.Arg<string>();
            return s.StartsWith("enc-") && Guid.TryParse(s[4..], out var g) ? g : (Guid?)null;
        });
    }

    [Fact]
    public async Task AdjustBalance_WhenValid_ShouldCreateMovementAndIncrementAdjustedDays()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Ahmed", LastName = "Ali" };
        var balance = new LeaveBalance { Id = _balanceId, StaffMemberId = _staffId, LeaveYear = 2026 };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);
        _movementRepo.GetByIdempotencyKeyAsync("ADJ-TEST-001", Arg.Any<CancellationToken>()).Returns((LeaveBalanceMovement?)null);

        _mapper.Map<LeaveBalanceMovementResponse>(Arg.Any<LeaveBalanceMovement>()).Returns(ci =>
        {
            var m = ci.Arg<LeaveBalanceMovement>();
            return new LeaveBalanceMovementResponse(
                $"enc-{m.Id}",
                $"enc-{m.LeaveBalanceId}",
                $"enc-{m.StaffMemberId}",
                m.MovementType,
                m.AmountDays,
                m.BalanceAfter,
                m.Reason,
                m.ReferenceId.HasValue ? $"enc-{m.ReferenceId.Value}" : null,
                m.IdempotencyKey,
                DateTime.UtcNow);
        });

        var handler = new AdjustLeaveBalanceCommandHandler(_balanceRepo, _movementRepo, _staffRepo, _uow, _idEncryption, _mapper);
        var command = new AdjustLeaveBalanceCommand(
            StaffMemberId: $"enc-{_staffId}",
            Year: 2026,
            Request: new AdjustLeaveBalanceRequest(AmountDays: 3, Reason: "Compensatory time credit", IdempotencyKey: "ADJ-TEST-001"));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        balance.AdjustedDays.Should().Be(3);
        balance.RemainingDays.Should().Be(3);

        await _movementRepo.Received(1).AddAsync(Arg.Is<LeaveBalanceMovement>(m =>
            m.MovementType == LeaveBalanceMovementType.ManualAdjustment &&
            m.AmountDays == 3 &&
            m.IdempotencyKey == "ADJ-TEST-001"), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdjustBalance_WhenRepeatedWithSameIdempotencyKey_ShouldReturnExistingMovementWithoutDoubleCredit()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Ahmed", LastName = "Ali" };
        var balance = new LeaveBalance { Id = _balanceId, StaffMemberId = _staffId, LeaveYear = 2026 };
        balance.ApplyAdjustment(3);

        var existingMovement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            LeaveBalanceId = balance.Id,
            StaffMemberId = _staffId,
            MovementType = LeaveBalanceMovementType.ManualAdjustment,
            AmountDays = 3,
            BalanceAfter = 3,
            Reason = "Compensatory time credit",
            IdempotencyKey = "ADJ-TEST-001"
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _movementRepo.GetByIdempotencyKeyAsync("ADJ-TEST-001", Arg.Any<CancellationToken>()).Returns(existingMovement);

        _mapper.Map<LeaveBalanceMovementResponse>(existingMovement).Returns(new LeaveBalanceMovementResponse(
            $"enc-{existingMovement.Id}",
            $"enc-{balance.Id}",
            $"enc-{_staffId}",
            LeaveBalanceMovementType.ManualAdjustment,
            3,
            3,
            "Compensatory time credit",
            null,
            "ADJ-TEST-001",
            DateTime.UtcNow));

        var handler = new AdjustLeaveBalanceCommandHandler(_balanceRepo, _movementRepo, _staffRepo, _uow, _idEncryption, _mapper);
        var command = new AdjustLeaveBalanceCommand(
            StaffMemberId: $"enc-{_staffId}",
            Year: 2026,
            Request: new AdjustLeaveBalanceRequest(AmountDays: 3, Reason: "Compensatory time credit", IdempotencyKey: "ADJ-TEST-001"));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{existingMovement.Id}");
        balance.AdjustedDays.Should().Be(3); // Not incremented again to 6!

        await _movementRepo.DidNotReceive().AddAsync(Arg.Any<LeaveBalanceMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetOpeningBalance_WhenValid_ShouldSetOpeningDaysAndRecordMovement()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Ahmed", LastName = "Ali" };
        var balance = new LeaveBalance { Id = _balanceId, StaffMemberId = _staffId, LeaveYear = 2026 };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);

        _mapper.Map<LeaveBalanceResponse>(balance).Returns(ci =>
        {
            var b = ci.Arg<LeaveBalance>();
            return new LeaveBalanceResponse(
                $"enc-{b.Id}",
                $"enc-{b.StaffMemberId}",
                "EMP-001",
                "Ahmed Ali",
                b.LeaveYear,
                b.EntitledDays,
                b.OpeningBalanceDays,
                b.CarriedOverDays,
                b.AdjustedDays,
                b.UsedDays,
                b.RemainingDays,
                b.PriorServiceYears,
                b.HasVerifiedDisability,
                b.IsHazardousLocation,
                b.CompanyPolicyDaysOverride,
                b.EntitlementRuleApplied,
                b.RequiresReview,
                b.ReviewReason,
                b.Notes,
                DateTime.UtcNow);
        });

        var handler = new SetOpeningBalanceCommandHandler(_balanceRepo, _movementRepo, _staffRepo, _uow, _idEncryption, _mapper);
        var command = new SetOpeningBalanceCommand(
            StaffMemberId: $"enc-{_staffId}",
            Year: 2026,
            Request: new SetOpeningBalanceRequest(OpeningBalanceDays: 5, Reason: "Brought forward from external HRMS"));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        balance.OpeningBalanceDays.Should().Be(5);
        balance.RemainingDays.Should().Be(5);

        await _movementRepo.Received(1).AddAsync(Arg.Is<LeaveBalanceMovement>(m =>
            m.MovementType == LeaveBalanceMovementType.OpeningBalance &&
            m.AmountDays == 5), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CalculateAnnualEntitlement_WhenStaffMemberEligible_ShouldApplyEgyptLabourLawRules()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            EmployeeCode = "EMP-001",
            FirstName = "Mohamed",
            LastName = "Hassan",
            HireDate = new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc) // 4 years service
        };
        var personalRecord = new StaffPersonalRecord
        {
            StaffMemberId = _staffId,
            DateOfBirth = new DateTime(1995, 5, 15, 0, 0, 0, DateTimeKind.Utc) // age 30 -> 21 statutory days
        };
        var balance = new LeaveBalance { Id = _balanceId, StaffMemberId = _staffId, LeaveYear = 2026 };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepo.GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(personalRecord);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);

        _mapper.Map<LeaveBalanceResponse>(balance).Returns(ci =>
        {
            var b = ci.Arg<LeaveBalance>();
            return new LeaveBalanceResponse(
                $"enc-{b.Id}",
                $"enc-{b.StaffMemberId}",
                staff.EmployeeCode,
                $"{staff.FirstName} {staff.LastName}".Trim(),
                b.LeaveYear,
                b.EntitledDays,
                b.OpeningBalanceDays,
                b.CarriedOverDays,
                b.AdjustedDays,
                b.UsedDays,
                b.RemainingDays,
                b.PriorServiceYears,
                b.HasVerifiedDisability,
                b.IsHazardousLocation,
                b.CompanyPolicyDaysOverride,
                b.EntitlementRuleApplied,
                b.RequiresReview,
                b.ReviewReason,
                b.Notes,
                DateTime.UtcNow);
        });

        var handler = new CalculateAnnualEntitlementCommandHandler(
            _balanceRepo,
            _movementRepo,
            _staffRepo,
            _personalRecordRepo,
            _calculator,
            _uow,
            _idEncryption,
            _mapper);

        var command = new CalculateAnnualEntitlementCommand(
            StaffMemberId: $"enc-{_staffId}",
            Year: 2026,
            Request: new CalculateEntitlementRequest(PriorServiceYears: 0, HasVerifiedDisability: false, IsHazardousLocation: false, CompanyPolicyDaysOverride: null));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        balance.EntitledDays.Should().Be(21);
        balance.RemainingDays.Should().Be(21);

        await _movementRepo.Received(1).AddAsync(Arg.Is<LeaveBalanceMovement>(m =>
            m.MovementType == LeaveBalanceMovementType.StatutoryAccrual &&
            m.AmountDays == 21), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLeaveType_WhenCasualLeave_ShouldDeductFromAnnualBalanceByDefault()
    {
        _leaveTypeRepo.ExistsByCodeAsync("CASUAL", null, Arg.Any<CancellationToken>()).Returns(false);

        _mapper.Map<LeaveTypeResponse>(Arg.Any<LeaveType>()).Returns(ci =>
        {
            var lt = ci.Arg<LeaveType>();
            return new LeaveTypeResponse(
                $"enc-{lt.Id}",
                lt.NameEn,
                lt.NameAr,
                lt.Code,
                lt.Category,
                lt.DeductsFromAnnualBalance,
                lt.MaxConsecutiveDays,
                lt.MaxDaysPerYear,
                lt.RequiresAttachment,
                lt.IsPaid,
                lt.IsActive,
                lt.Description,
                DateTime.UtcNow);
        });

        var handler = new CreateLeaveTypeCommandHandler(_leaveTypeRepo, _uow, _mapper);
        var command = new CreateLeaveTypeCommand(new CreateLeaveTypeRequest(
            NameEn: "Casual Leave",
            NameAr: "إجازة عارضة",
            Code: "CASUAL",
            Category: LeaveCategory.Casual,
            DeductsFromAnnualBalance: true,
            MaxConsecutiveDays: 2,
            MaxDaysPerYear: 6,
            RequiresAttachment: false,
            IsPaid: true,
            Description: "Short notice emergent leave"));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _leaveTypeRepo.Received(1).AddAsync(Arg.Is<LeaveType>(lt =>
            lt.Code == "CASUAL" &&
            lt.Category == LeaveCategory.Casual &&
            lt.DeductsFromAnnualBalance == true &&
            lt.MaxConsecutiveDays == 2 &&
            lt.MaxDaysPerYear == 6), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePublicHoliday_WhenValid_ShouldPersistBranchAndDate()
    {
        var holidayDate = new DateOnly(2026, 1, 7); // Coptic Christmas
        _holidayRepo.ExistsOnDateAsync(holidayDate, null, null, Arg.Any<CancellationToken>()).Returns(false);

        _mapper.Map<PublicHolidayResponse>(Arg.Any<PublicHoliday>()).Returns(ci =>
        {
            var ph = ci.Arg<PublicHoliday>();
            return new PublicHolidayResponse(
                $"enc-{ph.Id}",
                ph.NameEn,
                ph.NameAr,
                ph.Date,
                ph.Year,
                null,
                ph.IsActive,
                DateTime.UtcNow);
        });

        var handler = new CreatePublicHolidayCommandHandler(_holidayRepo, _uow, _idEncryption, _mapper);
        var command = new CreatePublicHolidayCommand(new CreatePublicHolidayRequest(
            NameEn: "Coptic Christmas Day",
            NameAr: "عيد الميلاد المجيد",
            Date: holidayDate,
            BranchId: null));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _holidayRepo.Received(1).AddAsync(Arg.Is<PublicHoliday>(ph =>
            ph.Date == holidayDate &&
            ph.NameEn == "Coptic Christmas Day" &&
            ph.BranchId == null), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
