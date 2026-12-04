using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

// ── 1. Execute Annual Leave Carryover Command ──

public sealed record ExecuteAnnualLeaveCarryoverCommand(ExecuteCarryoverRequest Request)
    : ICommand<ExecuteCarryoverResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ExecuteAnnualLeaveCarryoverCommandHandler
    : IRequestHandler<ExecuteAnnualLeaveCarryoverCommand, Result<ExecuteCarryoverResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ExecuteAnnualLeaveCarryoverCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<ExecuteCarryoverResponse>> Handle(
        ExecuteAnnualLeaveCarryoverCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        if (req.FromYear >= req.ToYear)
        {
            return Error.Validation(
                "InvalidYearSequence",
                "FromYear must be strictly earlier than ToYear."
            );
        }

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(req.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(req.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }
        }

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var priorYearBalances = await _balanceRepository.GetAllForYearAsync(
            req.FromYear,
            branchId,
            null,
            ct
        );
        var staffIds = priorYearBalances.Select(b => b.StaffMemberId).Distinct().ToList();
        var staffDict = (await _staffRepository.GetByIdsAsync(staffIds, ct)).ToDictionary(s =>
            s.Id
        );

        decimal maxCap = req.MaxCarryoverCap ?? 15m; // Company policy carryover cap
        var resultItems = new List<CarryoverResultItemDto>();
        decimal grandTotalCarried = 0m;
        decimal grandTotalOutstanding = 0m;
        int reviewCount = 0;

        foreach (var priorBalance in priorYearBalances)
        {
            decimal remainingFromPrior = priorBalance.RemainingDays;
            if (remainingFromPrior <= 0)
            {
                continue;
            }

            var carryoverInKey =
                $"carryover-{priorBalance.StaffMemberId}-{req.FromYear}-{req.ToYear}";
            var existingCarryover = await _movementRepository.GetByIdempotencyKeyAsync(
                carryoverInKey,
                ct
            );
            if (existingCarryover is not null)
            {
                // Already processed carryover for this employee and year range
                continue;
            }

            decimal eligibleCarry = Math.Min(remainingFromPrior, maxCap);
            decimal excessUncarried = remainingFromPrior - eligibleCarry;

            if (eligibleCarry <= 0)
            {
                continue;
            }

            bool isProtectedCategory = priorBalance.HasVerifiedDisability;

            var nextBalance = await _balanceRepository.GetByStaffAndYearAsync(
                priorBalance.StaffMemberId,
                req.ToYear,
                ct
            );
            if (nextBalance is null)
            {
                nextBalance = new LeaveBalance
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StaffMemberId = priorBalance.StaffMemberId,
                    LeaveYear = req.ToYear,
                    EntitledDays = 0,
                    CarriedOverDays = eligibleCarry,
                    OpeningBalanceDays = 0,
                    AdjustedDays = 0,
                    UsedDays = 0,
                };
                await _balanceRepository.AddAsync(nextBalance, ct);
            }
            else
            {
                nextBalance.CarriedOverDays += eligibleCarry;
                _balanceRepository.Update(nextBalance);
            }

            // 1. Credit movement on next year's balance
            var movementIn = new LeaveBalanceMovement
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeaveBalanceId = nextBalance.Id,
                StaffMemberId = priorBalance.StaffMemberId,
                MovementType = LeaveBalanceMovementType.Carryover,
                AmountDays = eligibleCarry,
                BalanceAfter = nextBalance.RemainingDays,
                Reason =
                    excessUncarried > 0
                        ? $"Annual leave roll from {req.FromYear} to {req.ToYear} (carried {eligibleCarry:0.##} days under {maxCap:0.##} cap; {excessUncarried:0.##} days remain outstanding in {req.FromYear} requiring statutory settlement under Law 14/2025 Art. 125)"
                        : $"Annual leave roll from {req.FromYear} to {req.ToYear} (carried {eligibleCarry:0.##} days)",
                ReferenceId = priorBalance.Id,
                IdempotencyKey = carryoverInKey,
            };
            await _movementRepository.AddAsync(movementIn, ct);

            // 2. Transfer out eligible carry from prior balance, preserving uncarried days as outstanding entitlement
            priorBalance.DebitUsedDays(eligibleCarry);

            var carryoverOutKey =
                $"carryover-out-{priorBalance.StaffMemberId}-{req.FromYear}-{req.ToYear}";
            var movementOut = new LeaveBalanceMovement
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeaveBalanceId = priorBalance.Id,
                StaffMemberId = priorBalance.StaffMemberId,
                MovementType = LeaveBalanceMovementType.Carryover,
                AmountDays = -eligibleCarry,
                BalanceAfter = priorBalance.RemainingDays,
                Reason =
                    $"Transferred {eligibleCarry:0.##} days to {req.ToYear} leave balance (Cap: {maxCap:0.##}). {(excessUncarried > 0 ? $"{excessUncarried:0.##} days remain outstanding for statutory settlement under Law 14/2025 Art. 125." : "Prior balance exhausted.")}",
                ReferenceId = nextBalance.Id,
                IdempotencyKey = carryoverOutKey,
            };
            await _movementRepository.AddAsync(movementOut, ct);

            // 3. If excess uncarried days exist, protect entitlements and flag for HR settlement review
            if (excessUncarried > 0)
            {
                priorBalance.RequiresReview = true;
                priorBalance.ReviewReason = isProtectedCategory
                    ? $"Employee has legally protected disability entitlement (Art. 124). Carryover capped at {maxCap:0.##} days; {excessUncarried:0.##} days remain outstanding in {req.FromYear} requiring statutory settlement/review under Law 14/2025 Art. 125."
                    : $"{excessUncarried:0.##} days exceed carryover cap of {maxCap:0.##} days and remain outstanding in {req.FromYear} for statutory settlement under Law 14/2025 Art. 125.";
                reviewCount++;
            }

            _balanceRepository.Update(priorBalance);

            staffDict.TryGetValue(priorBalance.StaffMemberId, out var staff);
            var fullName =
                staff != null
                    ? $"{staff.FirstName} {staff.LastName}".Trim()
                    : _idEncryption.Encrypt(priorBalance.StaffMemberId);

            resultItems.Add(
                new CarryoverResultItemDto(
                    StaffMemberId: _idEncryption.Encrypt(priorBalance.StaffMemberId),
                    StaffFullName: fullName,
                    RemainingFromPriorYear: remainingFromPrior,
                    CarriedOverDays: eligibleCarry,
                    NewTotalBalance: nextBalance.RemainingDays,
                    OutstandingUncarriedDays: excessUncarried,
                    RequiresReview: excessUncarried > 0,
                    ReviewReason: excessUncarried > 0 ? priorBalance.ReviewReason : null
                )
            );

            grandTotalCarried += eligibleCarry;
            grandTotalOutstanding += excessUncarried;
        }

        await _uow.SaveChangesAsync(ct);

        return Result.Success(
            new ExecuteCarryoverResponse(
                FromYear: req.FromYear,
                ToYear: req.ToYear,
                ProcessedEmployeesCount: resultItems.Count,
                TotalCarriedOverDays: grandTotalCarried,
                CarriedOverBalances: resultItems,
                TotalOutstandingUncarriedDays: grandTotalOutstanding,
                EmployeesRequiringReviewCount: reviewCount
            )
        );
    }
}

// ── 2. Record Non-Monetary Leave Settlement Command ──

public sealed record RecordLeaveSettlementCommand(RecordSettlementRequest Request)
    : ICommand<RecordSettlementResponse>,
        IIdempotentCommand,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RecordLeaveSettlementCommandHandler
    : IRequestHandler<RecordLeaveSettlementCommand, Result<RecordSettlementResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public RecordLeaveSettlementCommandHandler(
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IStaffMemberRepository staffRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _staffRepository = staffRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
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

        // Idempotency check: prevent duplicate debits on repeated settlement submissions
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
            TenantId = _currentUser.TenantId ?? staff.TenantId,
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
