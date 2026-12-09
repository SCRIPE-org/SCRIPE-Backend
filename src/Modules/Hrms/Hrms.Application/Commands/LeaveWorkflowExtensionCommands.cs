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

public sealed record ExecuteAnnualLeaveCarryoverCommand(ExecuteCarryoverRequest Request)
    : ICommand<ExecuteCarryoverResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Executes annual leave carryover for either a single authorized branch or the entire tenant when
/// tenant-wide scope is verified.
/// </summary>
public sealed class ExecuteAnnualLeaveCarryoverCommandHandler
    : IRequestHandler<ExecuteAnnualLeaveCarryoverCommand, Result<ExecuteCarryoverResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ExecuteAnnualLeaveCarryoverCommandHandler(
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

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Operational branch scope denies executing leave carryover for this branch."
                );
            }
        }
        else
        {
            var tenantWideError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                null,
                "Tenant-wide operational scope is required to execute carryover without a branch filter."
            );
            if (tenantWideError is not null)
            {
                return tenantWideError;
            }
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null)
            ?? Guid.Empty;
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

        decimal maxCap = req.MaxCarryoverCap ?? 15m;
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
