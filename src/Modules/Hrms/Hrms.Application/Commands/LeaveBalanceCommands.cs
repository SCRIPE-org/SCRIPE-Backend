using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record AdjustLeaveBalanceCommand(
    string StaffMemberId,
    int Year,
    AdjustLeaveBalanceRequest Request
) : ICommand<LeaveBalanceMovementResponse>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class AdjustLeaveBalanceCommandHandler
    : IRequestHandler<AdjustLeaveBalanceCommand, Result<LeaveBalanceMovementResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public AdjustLeaveBalanceCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveBalanceMovementResponse>> Handle(
        AdjustLeaveBalanceCommand command,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(command.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies adjusting leave balances for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var req = command.Request;
        if (!string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            var existingMovement = await _movementRepository.GetByIdempotencyKeyAsync(
                command.IdempotencyKey.Trim(),
                ct
            );
            if (existingMovement is not null)
            {
                return Result.Success(existingMovement.ToResponse(_ids));
            }
        }

        var balance = await _balanceRepository.GetByStaffAndYearAsync(
            staffId.Value,
            command.Year,
            ct
        );
        if (balance is null)
        {
            balance = new LeaveBalance
            {
                Id = Guid.NewGuid(),
                TenantId = staff.TenantId,
                StaffMemberId = staffId.Value,
                LeaveYear = command.Year,
            };
            await _balanceRepository.AddAsync(balance, ct);
        }

        balance.ApplyAdjustment(req.AmountDays);

        var movement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            TenantId = staff.TenantId,
            LeaveBalanceId = balance.Id,
            StaffMemberId = staffId.Value,
            MovementType = LeaveBalanceMovementType.ManualAdjustment,
            AmountDays = req.AmountDays,
            BalanceAfter = balance.RemainingDays,
            Reason = req.Reason.Trim(),
            IdempotencyKey = string.IsNullOrWhiteSpace(command.IdempotencyKey)
                ? null
                : command.IdempotencyKey.Trim(),
        };

        await _movementRepository.AddAsync(movement, ct);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(movement.ToResponse(_ids));
    }
}

public sealed record SetOpeningBalanceCommand(
    string StaffMemberId,
    int Year,
    SetOpeningBalanceRequest Request
) : ICommand<LeaveBalanceResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SetOpeningBalanceCommandHandler
    : IRequestHandler<SetOpeningBalanceCommand, Result<LeaveBalanceResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public SetOpeningBalanceCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveBalanceResponse>> Handle(
        SetOpeningBalanceCommand command,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(command.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies setting opening leave balances for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var req = command.Request;
        var balance = await _balanceRepository.GetByStaffAndYearAsync(
            staffId.Value,
            command.Year,
            ct
        );
        if (balance is null)
        {
            balance = new LeaveBalance
            {
                Id = Guid.NewGuid(),
                TenantId = staff.TenantId,
                StaffMemberId = staffId.Value,
                LeaveYear = command.Year,
            };
            await _balanceRepository.AddAsync(balance, ct);
        }

        balance.SetOpeningBalance(req.OpeningBalanceDays);

        var movement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            TenantId = staff.TenantId,
            LeaveBalanceId = balance.Id,
            StaffMemberId = staffId.Value,
            MovementType = LeaveBalanceMovementType.OpeningBalance,
            AmountDays = req.OpeningBalanceDays,
            BalanceAfter = balance.RemainingDays,
            Reason = req.Reason.Trim(),
        };

        await _movementRepository.AddAsync(movement, ct);
        await _uow.SaveChangesAsync(ct);

        var res = balance.ToResponse(_ids);
        return Result.Success(
            res with
            {
                EmployeeCode = staff.EmployeeCode,
                StaffFullName = $"{staff.FirstName} {staff.LastName}".Trim(),
            }
        );
    }
}
