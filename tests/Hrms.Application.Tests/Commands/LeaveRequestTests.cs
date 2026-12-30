using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Security;
using Core.Domain.Enums;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class LeaveRequestTests
{
    private readonly ILeaveRequestRepository _requestRepo =
        Substitute.For<ILeaveRequestRepository>();
    private readonly ILeaveBalanceRepository _balanceRepo =
        Substitute.For<ILeaveBalanceRepository>();
    private readonly ILeaveBalanceMovementRepository _movementRepo =
        Substitute.For<ILeaveBalanceMovementRepository>();
    private readonly ILeaveTypeRepository _leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly SecureIdMapper _ids;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _leaveTypeId = Guid.NewGuid();
    private readonly Guid _requestId = Guid.NewGuid();
    private readonly Guid _balanceId = Guid.NewGuid();

    public LeaveRequestTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                return s.StartsWith("enc-") && Guid.TryParse(s[4..], out var g) ? g : (Guid?)null;
            });
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));

        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenStartDateAfterEndDate_ShouldReturnValidationError()
    {
        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _uow,
            _idEncryption,
            _ids,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 6, 10),
            new DateOnly(2026, 6, 5),
            null,
            "Vacation"
        );

        var result = await handler.Handle(
            new SubmitLeaveRequestCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidDates");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenAttachmentRequiredAndMissing_ShouldReturnValidationError()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
            IsActive = true,
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Sick Leave",
            RequiresAttachment = true,
            IsActive = true,
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _uow,
            _idEncryption,
            _ids,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );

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

        var result = await handler.Handle(
            new SubmitLeaveRequestCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AttachmentRequired");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenPeriodOverlaps_ShouldReturnConflictError()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
            IsActive = true,
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            RequiresAttachment = false,
            IsActive = true,
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _requestRepo
            .HasOverlappingRequestAsync(
                Arg.Any<Guid>(),
                _staffId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _uow,
            _idEncryption,
            _ids,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 5),
            5,
            "Summer break"
        );

        var result = await handler.Handle(
            new SubmitLeaveRequestCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("OverlappingLeave");
    }

    [Fact]
    public async Task SubmitLeaveRequest_WhenValid_ShouldCreatePendingRequest()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
            IsActive = true,
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            Code = "ANNUAL",
            NameEn = "Annual Leave",
            NameAr = "إجازة سنوية",
            Category = LeaveCategory.Annual,
            DeductsFromAnnualBalance = true,
            RequiresAttachment = false,
            IsActive = true,
        };

        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _requestRepo
            .HasOverlappingRequestAsync(
                Arg.Any<Guid>(),
                _staffId,
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnly>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new SubmitLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _uow,
            _idEncryption,
            _ids,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );

        var req = new CreateLeaveRequestRequest(
            $"enc-{_staffId}",
            $"enc-{_leaveTypeId}",
            new DateOnly(2026, 7, 10),
            new DateOnly(2026, 7, 14),
            5,
            "Family trip"
        );

        var result = await handler.Handle(
            new SubmitLeaveRequestCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Pending);
        result.Value.TotalDays.Should().Be(5);
        await _requestRepo
            .Received(1)
            .AddAsync(Arg.Any<LeaveRequest>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveLeaveRequest_WhenValidAndDeductsBalance_ShouldDebitBalanceAndRecordMovement()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
            IsActive = true,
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
            Id = _requestId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Pending,
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 2,
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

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
            scopeResolver: _scopeResolver
        );

        var cmd = new ApproveLeaveRequestCommand(
            $"enc-{_requestId}",
            new ApproveLeaveRequestRequest("Approved by manager")
        );
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Approved);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Approved);
        balance.UsedDays.Should().Be(7); // 2 + 5
        balance.RemainingDays.Should().Be(14); // 21 - 7

        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.LeaveDebit
                    && m.AmountDays == -5
                    && m.BalanceAfter == 14
                ),
                Arg.Any<CancellationToken>()
            );

        _balanceRepo.Received(1).Update(balance);
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveLeaveRequest_WhenBalanceInsufficient_ShouldReturnValidationError()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
        };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 10),
            TotalDays = 10,
            Status = LeaveRequestStatus.Pending,
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 15, // Remaining: 6 days < requested 10 days
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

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
            scopeResolver: _scopeResolver
        );

        var cmd = new ApproveLeaveRequestCommand(
            $"enc-{_requestId}",
            new ApproveLeaveRequestRequest("Approved")
        );
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InsufficientLeaveBalance");
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Pending); // Unchanged
    }

    [Fact]
    public async Task RejectLeaveRequest_WhenValid_ShouldSetStatusRejectedWithoutDebitingBalance()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
        };
        var leaveType = new LeaveType { Id = _leaveTypeId, NameEn = "Annual Leave" };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 9, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Pending,
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);

        var handler = new RejectLeaveRequestCommandHandler(
            _requestRepo,
            _staffRepo,
            _leaveTypeRepo,
            _uow,
            _currentUser,
            _idEncryption,
            _ids,
            scopeResolver: _scopeResolver
        );

        var cmd = new RejectLeaveRequestCommand(
            $"enc-{_requestId}",
            new RejectLeaveRequestRequest("Project deadline clash")
        );
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Rejected);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Rejected);
        leaveRequest.DecisionReason.Should().Be("Project deadline clash");

        // Zero balance movements
        await _movementRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<LeaveBalanceMovement>(), Arg.Any<CancellationToken>());
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, "Verified")]
    [InlineData(false, "Verified")]
    [InlineData(true, "Unverified")]
    [InlineData(false, "Unverified")]
    [InlineData(true, "WrongStaff")]
    [InlineData(false, "WrongStaff")]
    [InlineData(true, "WrongTenant")]
    [InlineData(false, "WrongTenant")]
    [InlineData(true, "Inactive")]
    [InlineData(false, "Inactive")]
    [InlineData(true, "MissingStaff")]
    [InlineData(false, "MissingStaff")]
    [InlineData(true, "LookupFailed")]
    [InlineData(false, "LookupFailed")]
    [InlineData(true, "LookupCanceled")]
    [InlineData(false, "LookupCanceled")]
    public async Task LeaveDecision_OnlyNotifiesVerifiedActiveStaffInRequestTenant(
        bool approve,
        string recipientState
    )
    {
        var userId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Test",
            LastName = "Staff",
            IsActive = true,
            IdentityUserId = userId,
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Test Leave",
            DeductsFromAnnualBalance = false,
        };
        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 9, 2),
            TotalDays = 2,
            Status = LeaveRequestStatus.Pending,
        };

        var staffReader = Substitute.For<IStaffReader>();
        var notifier = Substitute.For<INotificationService>();
        var approveLogger = Substitute.For<ILogger<ApproveLeaveRequestCommandHandler>>();
        var rejectLogger = Substitute.For<ILogger<RejectLeaveRequestCommandHandler>>();
        var recipient = new StaffSummary(
            _staffId,
            _tenantId,
            staff.DisplayName,
            null,
            true,
            userId
        );
        recipient = recipientState switch
        {
            "Unverified" => recipient with { IdentityUserId = null },
            "WrongStaff" => recipient with { StaffId = Guid.NewGuid() },
            "WrongTenant" => recipient with { TenantId = Guid.NewGuid() },
            "Inactive" => recipient with { IsActive = false },
            _ => recipient,
        };

        using var cancellation = new CancellationTokenSource();
        var ct = cancellation.Token;
        var staffRead =
            recipientState == "MissingStaff"
                ? Result.Failure<StaffSummary>(
                    Error.NotFound("StaffNotFound", "Staff member was not found.")
                )
                : Result.Success(recipient);
        staffReader
            .GetByIdAsync(_tenantId, _staffId, ct)
            .Returns(_ =>
            {
                if (recipientState == "LookupCanceled")
                {
                    cancellation.Cancel();
                    return Task.FromCanceled<Result<StaffSummary>>(ct);
                }

                return recipientState == "LookupFailed"
                    ? Task.FromException<Result<StaffSummary>>(
                        new InvalidOperationException("Sensitive lookup failure details")
                    )
                    : Task.FromResult(staffRead);
            });
        _requestRepo.GetByIdAsync(_requestId, ct).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, ct).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, ct).Returns(leaveType);

        var decisionTask = approve
            ? new ApproveLeaveRequestCommandHandler(
                _requestRepo,
                _staffRepo,
                _leaveTypeRepo,
                _balanceRepo,
                _movementRepo,
                _uow,
                _currentUser,
                _idEncryption,
                _ids,
                notificationService: notifier,
                scopeResolver: _scopeResolver,
                staffReader: staffReader,
                logger: approveLogger
            ).Handle(
                new ApproveLeaveRequestCommand(
                    $"enc-{_requestId}",
                    new ApproveLeaveRequestRequest("Approved")
                ),
                ct
            )
            : new RejectLeaveRequestCommandHandler(
                _requestRepo,
                _staffRepo,
                _leaveTypeRepo,
                _uow,
                _currentUser,
                _idEncryption,
                _ids,
                notificationService: notifier,
                scopeResolver: _scopeResolver,
                staffReader: staffReader,
                logger: rejectLogger
            ).Handle(
                new RejectLeaveRequestCommand(
                    $"enc-{_requestId}",
                    new RejectLeaveRequestRequest("Rejected")
                ),
                ct
            );

        var status = approve ? LeaveRequestStatus.Approved : LeaveRequestStatus.Rejected;
        if (recipientState == "LookupCanceled")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decisionTask);
        }
        else
        {
            var result = await decisionTask;
            result.IsSuccess.Should().BeTrue();
            result.Value.Status.Should().Be(status);
        }

        leaveRequest.Status.Should().Be(status);
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(ct);
        await staffReader.Received(1).GetByIdAsync(_tenantId, _staffId, ct);

        var logCalls = approve ? approveLogger.ReceivedCalls() : rejectLogger.ReceivedCalls();
        if (recipientState == "LookupFailed")
        {
            var warning = Assert.Single(logCalls).GetArguments();
            Assert.Equal(LogLevel.Warning, warning[0]);
            Assert.Equal(
                "Leave decision notification skipped because recipient lookup failed.",
                warning[2]?.ToString()
            );
            Assert.Null(warning[3]);
        }
        else
        {
            Assert.Empty(logCalls);
        }

        if (recipientState == "Verified")
        {
            var decision = approve ? "approved" : "rejected";
            Assert.Single(notifier.ReceivedCalls());
            await notifier
                .Received(1)
                .SendAsync(
                    title: Arg.Any<string>(),
                    body: Arg.Any<string>(),
                    type: approve ? NotificationType.Success : NotificationType.Warning,
                    target: NotificationTarget.User,
                    userId: userId,
                    tenantId: _tenantId,
                    category: NotificationCategory.Activity,
                    actionUrl: "/hrms/leaves",
                    metadataJson: Arg.Is<string?>(value => value == null),
                    ct: ct,
                    idempotencyKey: $"hrms:leave-request:{_requestId}:{decision}",
                    titleEn: Arg.Any<string>(),
                    titleAr: Arg.Any<string>(),
                    bodyEn: Arg.Any<string>(),
                    bodyAr: Arg.Any<string>()
                );
        }
        else
        {
            Assert.Empty(notifier.ReceivedCalls());
        }
    }

    [Fact]
    public async Task CancelLeaveRequest_WhenApprovedAndDeducted_ShouldRevertBalanceAndRecordMovement()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Youssef",
            LastName = "Ibrahim",
        };
        var leaveType = new LeaveType
        {
            Id = _leaveTypeId,
            NameEn = "Annual Leave",
            DeductsFromAnnualBalance = true,
        };

        var leaveRequest = new LeaveRequest
        {
            Id = _requestId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            LeaveTypeId = _leaveTypeId,
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 5),
            TotalDays = 5,
            Status = LeaveRequestStatus.Approved,
        };

        var balance = new LeaveBalance
        {
            Id = _balanceId,
            StaffMemberId = _staffId,
            LeaveYear = 2026,
            EntitledDays = 21,
            UsedDays = 7, // Contains 5 days from this request
        };

        _requestRepo.GetByIdAsync(_requestId, Arg.Any<CancellationToken>()).Returns(leaveRequest);
        _staffRepo.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _leaveTypeRepo.GetByIdAsync(_leaveTypeId, Arg.Any<CancellationToken>()).Returns(leaveType);
        _balanceRepo
            .GetByStaffAndYearAsync(_staffId, 2026, Arg.Any<CancellationToken>())
            .Returns(balance);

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
            scopeResolver: _scopeResolver
        );

        var cmd = new CancelLeaveRequestCommand(
            $"enc-{_requestId}",
            new CancelLeaveRequestRequest("Trip cancelled")
        );
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeaveRequestStatus.Cancelled);
        leaveRequest.Status.Should().Be(LeaveRequestStatus.Cancelled);
        balance.UsedDays.Should().Be(2); // 7 - 5
        balance.RemainingDays.Should().Be(19); // 21 - 2

        await _movementRepo
            .Received(1)
            .AddAsync(
                Arg.Is<LeaveBalanceMovement>(m =>
                    m.MovementType == LeaveBalanceMovementType.LeaveReversal
                    && m.AmountDays == 5
                    && m.BalanceAfter == 19
                ),
                Arg.Any<CancellationToken>()
            );

        _balanceRepo.Received(1).Update(balance);
        _requestRepo.Received(1).Update(leaveRequest);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
