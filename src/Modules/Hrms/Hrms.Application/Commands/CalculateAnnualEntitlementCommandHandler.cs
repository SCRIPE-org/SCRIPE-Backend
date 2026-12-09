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

public sealed record CalculateAnnualEntitlementCommand(
    string StaffMemberId,
    int Year,
    CalculateEntitlementRequest Request
) : ICommand<LeaveBalanceResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Calculates and records statutory annual leave entitlement with fail-closed branch scope enforcement.
/// </summary>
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
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CalculateAnnualEntitlementCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        IEgyptAnnualLeaveCalculator calculator,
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
        _personalRecordRepository = personalRecordRepository;
        _calculator = calculator;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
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

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies calculating leave entitlement for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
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
        var companyOverride = command.Request.CompanyPolicyDaysOverride
            ?? balance.CompanyPolicyDaysOverride;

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
