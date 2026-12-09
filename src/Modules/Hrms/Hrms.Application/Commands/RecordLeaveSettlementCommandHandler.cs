using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record RecordLeaveSettlementCommand(RecordSettlementRequest Request)
    : ICommand<RecordSettlementResponse>,
        IIdempotentCommand,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Records a non-monetary leave settlement after enforcing tenant ownership and fail-closed
/// operational branch access against the staff member.
/// </summary>
public sealed class RecordLeaveSettlementCommandHandler
    : IRequestHandler<RecordLeaveSettlementCommand, Result<RecordSettlementResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public RecordLeaveSettlementCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<RecordSettlementResponse>> Handle(
        RecordLeaveSettlementCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        if (req.SettledDays <= 0)
        {
            return Error.Validation(
                "InvalidSettledDays",
                "Settled days must be strictly greater than 0."
            );
        }

        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return Error.Validation(
                "ReasonRequired",
                "Documented settlement reason or HR exit reference is required."
            );
        }

        var staffMemberId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffMemberId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member was not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies recording leave settlements for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var balance = await _balanceRepository.GetByStaffAndYearAsync(
            staffMemberId.Value,
            req.LeaveYear,
            ct
        );
        if (balance is null)
        {
            return Error.NotFound(
                "BalanceNotFound",
                $"Leave balance for staff member in year {req.LeaveYear} was not found."
            );
        }

        if (balance.RemainingDays < req.SettledDays)
        {
            return Error.Validation(
                "InsufficientBalanceForSettlement",
                $"Cannot settle {req.SettledDays} days. Employee has only {balance.RemainingDays} remaining days."
            );
        }

        decimal prevRemaining = balance.RemainingDays;
        var idempotencyKey = !string.IsNullOrWhiteSpace(command.IdempotencyKey)
            ? command.IdempotencyKey.Trim()
            : $"settlement-{staff.Id}-{req.LeaveYear}-{req.SettledDays:0.##}-{req.Reason.Trim()}";

        var existingMovement = await _movementRepository.GetByIdempotencyKeyAsync(
            idempotencyKey,
            ct
        );
        if (existingMovement is not null)
        {
            return Result.Success(
                new RecordSettlementResponse(
                    StaffMemberId: _idEncryption.Encrypt(staff.Id),
                    LeaveYear: req.LeaveYear,
                    SettledDays: req.SettledDays,
                    PreviousRemainingDays: existingMovement.BalanceAfter
                        - existingMovement.AmountDays,
                    NewRemainingDays: existingMovement.BalanceAfter,
                    SettlementMovementId: _idEncryption.Encrypt(existingMovement.Id),
                    Reason: req.Reason.Trim(),
                    OutstandingDaysBefore: existingMovement.BalanceAfter
                        - existingMovement.AmountDays,
                    OutstandingDaysAfter: existingMovement.BalanceAfter,
                    EmployeeCode: staff.EmployeeCode,
                    StaffFullName: $"{staff.FirstName} {staff.LastName}".Trim(),
                    SettledAt: existingMovement.CreatedAt
                )
            );
        }

        balance.DebitUsedDays(req.SettledDays);
        _balanceRepository.Update(balance);

        var movement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            TenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, staff.TenantId)
                ?? staff.TenantId,
            LeaveBalanceId = balance.Id,
            StaffMemberId = staff.Id,
            MovementType = LeaveBalanceMovementType.Settlement,
            AmountDays = -req.SettledDays,
            BalanceAfter = balance.RemainingDays,
            Reason =
                $"Non-monetary leave settlement: {req.Reason.Trim()} [Outstanding Before: {prevRemaining:0.##}, Settled: {req.SettledDays:0.##}, Outstanding After: {balance.RemainingDays:0.##}]",
            IdempotencyKey = idempotencyKey,
        };

        await _movementRepository.AddAsync(movement, ct);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(
            new RecordSettlementResponse(
                StaffMemberId: _idEncryption.Encrypt(staff.Id),
                LeaveYear: req.LeaveYear,
                SettledDays: req.SettledDays,
                PreviousRemainingDays: prevRemaining,
                NewRemainingDays: balance.RemainingDays,
                SettlementMovementId: _idEncryption.Encrypt(movement.Id),
                Reason: req.Reason.Trim(),
                OutstandingDaysBefore: prevRemaining,
                OutstandingDaysAfter: balance.RemainingDays,
                EmployeeCode: staff.EmployeeCode,
                StaffFullName: $"{staff.FirstName} {staff.LastName}".Trim(),
                SettledAt: DateTime.UtcNow
            )
        );
    }
}
