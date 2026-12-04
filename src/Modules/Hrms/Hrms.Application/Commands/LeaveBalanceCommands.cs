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

    public AdjustLeaveBalanceCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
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

        var req = command.Request;

        // Idempotency check: prevent duplicate manual balance adjustments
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

    public SetOpeningBalanceCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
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

public sealed record CalculateAnnualEntitlementCommand(
    string StaffMemberId,
    int Year,
    CalculateEntitlementRequest Request
) : ICommand<LeaveBalanceResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CalculateAnnualEntitlementCommandHandler
    : IRequestHandler<CalculateAnnualEntitlementCommand, Result<LeaveBalanceResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly IEgyptAnnualLeaveCalculator _calculator;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public CalculateAnnualEntitlementCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        IEgyptAnnualLeaveCalculator calculator,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _personalRecordRepository = personalRecordRepository;
        _calculator = calculator;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<LeaveBalanceResponse>> Handle(
        CalculateAnnualEntitlementCommand command,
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

        var personalRecord = await _personalRecordRepository.GetByStaffMemberIdAsync(
            staffId.Value,
            ct
        );
        DateOnly? dob = null;
        if (personalRecord?.DateOfBirth.HasValue == true)
        {
            dob = DateOnly.FromDateTime(personalRecord.DateOfBirth.Value);
        }

        var hireDateOnly = DateOnly.FromDateTime(staff.HireDate);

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

        var priorService = command.Request.PriorServiceYears ?? balance.PriorServiceYears;
        var disability = command.Request.HasVerifiedDisability ?? balance.HasVerifiedDisability;
        var hazardous = command.Request.IsHazardousLocation ?? balance.IsHazardousLocation;
        var companyOverride =
            command.Request.CompanyPolicyDaysOverride ?? balance.CompanyPolicyDaysOverride;

        var calcInput = new AnnualLeaveCalculationInput(
            HireDate: hireDateOnly,
            DateOfBirth: dob,
            LeaveYear: command.Year,
            PriorServiceYears: priorService,
            HasVerifiedDisability: disability,
            IsHazardousLocation: hazardous,
            CompanyPolicyDaysOverride: companyOverride
        );

        var calcResult = _calculator.Calculate(calcInput);

        balance.PriorServiceYears = priorService;
        balance.HasVerifiedDisability = disability;
        balance.IsHazardousLocation = hazardous;
        balance.CompanyPolicyDaysOverride = companyOverride;
        balance.SetEntitlement(
            calcResult.EntitledDays,
            calcResult.RuleApplied,
            calcResult.RequiresReview,
            calcResult.ReviewReason
        );

        var movement = new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(),
            TenantId = staff.TenantId,
            LeaveBalanceId = balance.Id,
            StaffMemberId = staffId.Value,
            MovementType = LeaveBalanceMovementType.StatutoryAccrual,
            AmountDays = calcResult.EntitledDays,
            BalanceAfter = balance.RemainingDays,
            Reason = $"Annual entitlement evaluated: {calcResult.RuleApplied}",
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
