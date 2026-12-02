using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class Phase04Sprint02LeaveRequestTests
{
    private readonly ILeaveRequestRepository _requestRepo = Substitute.For<ILeaveRequestRepository>();
    private readonly ILeaveBalanceRepository _balanceRepo = Substitute.For<ILeaveBalanceRepository>();
    private readonly ILeaveBalanceMovementRepository _movementRepo = Substitute.For<ILeaveBalanceMovementRepository>();
    private readonly ILeaveTypeRepository _leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _leaveTypeId = Guid.NewGuid();
    private readonly Guid _requestId = Guid.NewGuid();
    private readonly Guid _balanceId = Guid.NewGuid();

    public Phase04Sprint02LeaveRequestTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(ci =>
        {
            var s = ci.Arg<string>();
            return s.StartsWith("enc-") && Guid.TryParse(s[4..], out var g) ? g : (Guid?)null;
        });

        _currentUser.Id.Returns(Guid.NewGuid());
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenStartDateAfterEndDate_ShouldReturnValidationError()
    {
        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _uow, _idEncryption, _mapper);

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 6, 10),
            new DateOnly(2026, 6, 5),
            null,
            "Vacation"
        );

        var result = await handler.Handle(new SubmitLeaveRequestCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidDates");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenAttachmentRequiredAndMissing_ShouldReturnValidationError()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim", IsActive = true };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Sick Leave",
            RequiresAttachment = true,
            IsActive = true
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _uow, _idEncryption, _mapper);

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 3),
            3,
            "Medical illness",
            AttachmentMediaId: null,
            AttachmentFileName: null
        );

        var result = await handler.Handle(new SubmitLeaveRequestCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AttachmentRequired");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenPeriodOverlaps_ShouldReturnConflictError()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim", IsActive = true };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            RequiresAttachment = false,
            IsActive = true
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _requestRepo.HasOverlappingRequestAsync(Arg.Any<Guid>(), _staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _uow, _idEncryption, _mapper);

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 5),
            5,
            "Summer break"
        );

        var result = await handler.Handle(new SubmitLeaveRequestCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("OverlappingLeave");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenValid_ShouldCreatePendingRequest()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim", IsActive = true };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            NameAr = "إجازة سنوية",
            Category = LeaveCategory.Annual,
            DeductsFromAnnualBalance = true,
            RequiresAttachment = false,
            IsActive = true
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _requestRepo.HasOverlappingRequestAsync(Arg.Any<Guid>(), _staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        _mapper.Map<LeaveRequestResponse>(Arg.Any<LeaveRequest>()).Returns(ci =>
        {
            var r = ci.Arg<LeaveRequest>();
            return new LeaveRequestResponse(
                $"enc-{r.Id}",
                $"enc-{r.StaffMemberId}",
                staff.EmployeeCode,
                $"{staff.FirstName} {staff.LastName}",
                null,
                null,
                $"enc-{r.LeaveTypeId}",
                leaveType.Code,
                leaveType.NameEn,
                leaveType.NameAr,
                leaveType.Category,
                leaveType.DeductsFromAnnualBalance,
                r.StartDate,
                r.EndDate,
                r.TotalDays,
                r.Status,
                r.Reason,
                r.AttachmentMediaId,
                r.AttachmentFileName,
                r.DecisionByUserId,
                r.DecisionAt,
                r.DecisionReason,
                r.CancellationReason,
                r.CancelledAt,
                r.CancelledByUserId,
                r.CreatedAt
            );
        });

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _uow, _idEncryption, _mapper);

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 7, 10),
            new DateOnly(2026, 7, 14),
            5,
            "Family trip"
        );

        var result = await handler.Handle(new SubmitLeaveRequestCommand(req), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Pending);
        result.Value.TotalDays.Should().Be(5);
        await _requestRepo.Received(1).AddAsync(Arg.Any<LeaveRequest>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveLeaveRequest_WhenValidAndDeductsBalance_ShouldDebitBalanceAndRecordMovement()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim", IsActive = true };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
            IsActive = true
        };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Pending
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 2
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);

        _mapper.Map<LeaveRequestResponse>(Arg.Any<LeaveRequest>()).Returns(ci =>
        {
            var r = ci.Arg<LeaveRequest>();
            return new LeaveRequestResponse(
                $"enc-{r.Id}",
                $"enc-{r.StaffMemberId}",
                staff.EmployeeCode,
                $"{staff.FirstName} {staff.LastName}",
                null,
                null,
                $"enc-{r.LeaveTypeId}",
                leaveType.Code,
                leaveType.NameEn,
                string.Empty,
                LeaveCategory.Annual,
                true,
                r.StartDate,
                r.EndDate,
                r.TotalDays,
                r.Status,
                r.Reason,
                null,
                null,
                r.DecisionByUserId,
                r.DecisionAt,
                r.DecisionReason,
                null,
                null,
                null,
                r.CreatedAt
            );
        });

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _balanceRepo, _movementRepo, _uow, _currentUser, _idEncryption, _mapper);

        var cmd = new ApproveLeaveRequestCommand($"enc-{_requestId}", new ApproveLeaveRequestRequest("Approved by manager"));
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Approved);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Approved);
        balance.UsedDays.Should().Be(7); // 2 + 5
        balance.RemainingDays.Should().Be(14); // 21 - 7

        await _movementRepo.Received(1).AddAsync(Arg.Is<LeaveBalanceMovement>(m =>
            m.MovementType == LeaveBalanceMovementType.LeaveDebit &&
            m.AmountDays == -5 &&
            m.BalanceAfter == 14
        ), Arg.Any<CancellationToken>());

        _balanceRepo.Received(1).Update(balance);
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveLeaveRequest_WhenBalanceInsufficient_ShouldReturnValidationError()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim" };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true
        };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 10),
            TotalDays = 10,
            Status = LeaveRequestStatus.Pending
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 15 // Remaining: 6 days < requested 10 days
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);

        var handler = new ApproveLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _balanceRepo, _movementRepo, _uow, _currentUser, _idEncryption, _mapper);

        var cmd = new ApproveLeaveRequestCommand($"enc-{_requestId}", new ApproveLeaveRequestRequest("Approved"));
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InsufficientLeaveBalance");
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Pending); // Unchanged
    }

    [Fact]
    public async Task RejectLeaveRequest_WhenValid_ShouldSetStatusRejectedWithoutDebitingBalance()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim" };
        var leaveType = new LeaveType { Id = _leaveTypeId, NameEn = "Annual Leave" };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 9, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Pending
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        _mapper.Map<LeaveRequestResponse>(Arg.Any<LeaveRequest>()).Returns(ci =>
        {
            var r = ci.Arg<LeaveRequest>();
            return new LeaveRequestResponse(
                $"enc-{r.Id}",
                $"enc-{r.StaffMemberId}",
                staff.EmployeeCode,
                $"{staff.FirstName} {staff.LastName}",
                null,
                null,
                $"enc-{r.LeaveTypeId}",
                leaveType.Code,
                leaveType.NameEn,
                string.Empty,
                LeaveCategory.Annual,
                true,
                r.StartDate,
                r.EndDate,
                r.TotalDays,
                r.Status,
                r.Reason,
                null,
                null,
                r.DecisionByUserId,
                r.DecisionAt,
                r.DecisionReason,
                null,
                null,
                null,
                r.CreatedAt
            );
        });

        var handler = new RejectLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _uow, _currentUser, _idEncryption, _mapper);

        var cmd = new RejectLeaveRequestCommand($"enc-{_requestId}", new RejectLeaveRequestRequest("Project deadline clash"));
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Rejected);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Rejected);
        leaveRequest.DecisionReason.Should().Be("Project deadline clash");

        // Zero balance movements
        await _movementRepo.DidNotReceive().AddAsync(Arg.Any<LeaveBalanceMovement>(), Arg.Any<CancellationToken>());
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelLeaveRequest_WhenApprovedAndDeducted_ShouldRevertBalanceAndRecordMovement()
    {
        var staff = new StaffMember { Id = _staffId, EmployeeCode = "EMP-001", FirstName = "Youssef", LastName = "Ibrahim" };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true
        };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Approved
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 7 // Contains 5 days from this request
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo.GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>()).Returns(balance);

        _mapper.Map<LeaveRequestResponse>(Arg.Any<LeaveRequest>()).Returns(ci =>
        {
            var r = ci.Arg<LeaveRequest>();
            return new LeaveRequestResponse(
                $"enc-{r.Id}",
                $"enc-{r.StaffMemberId}",
                staff.EmployeeCode,
                $"{staff.FirstName} {staff.LastName}",
                null,
                null,
                $"enc-{r.LeaveTypeId}",
                leaveType.Code,
                leaveType.NameEn,
                string.Empty,
                LeaveCategory.Annual,
                true,
                r.StartDate,
                r.EndDate,
                r.TotalDays,
                r.Status,
                r.Reason,
                null,
                null,
                r.DecisionByUserId,
                r.DecisionAt,
                r.DecisionReason,
                r.CancellationReason,
                r.CancelledAt,
                r.CancelledByUserId,
                r.CreatedAt
            );
        });

        var handler = new CancelLeaveRequestCommandHandler(
            _requestRepo, _staffRepo, _leaveTypeRepo, _balanceRepo, _movementRepo, _uow, _currentUser, _idEncryption, _mapper);

        var cmd = new CancelLeaveRequestCommand($"enc-{_requestId}", new CancelLeaveRequestRequest("Trip cancelled"));
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Cancelled);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Cancelled);
        balance.UsedDays.Should().Be(2); // 7 - 5
        balance.RemainingDays.Should().Be(19); // 21 - 2

        await _movementRepo.Received(1).AddAsync(Arg.Is<LeaveBalanceMovement>(m =>
            m.MovementType == LeaveBalanceMovementType.LeaveReversal &&
            m.AmountDays == 5 &&
            m.BalanceAfter == 19
        ), Arg.Any<CancellationToken>());

        _balanceRepo.Received(1).Update(balance);
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
