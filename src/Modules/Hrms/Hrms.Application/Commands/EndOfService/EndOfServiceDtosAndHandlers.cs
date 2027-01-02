using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EndOfService;

public sealed record EndOfServiceSettlementDto(
    string Id,
    string SettlementNumber,
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? JobTitle,
    DateOnly HireDate,
    DateOnly TerminationDate,
    EndOfServiceReason Reason,
    decimal ServiceYears,
    decimal? LastMonthlySalary,
    decimal? GratuityAmount,
    decimal UnusedLeaveDays,
    decimal? LeaveEncashmentAmount,
    decimal? UnpaidWagesAmount,
    decimal? OutstandingAdvanceDeduction,
    decimal? UnappliedPenaltyDeduction,
    decimal? OtherAdjustments,
    decimal? NetSettlementAmount,
    string Currency,
    EndOfServiceStatus Status,
    int OutstandingCustodyCount,
    bool CustodyCleared,
    bool FinanceCleared,
    bool HrCleared,
    bool SiteManagerCleared,
    string? ClearanceOverrideReason,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    DateTimeOffset? FinalizedAtUtc,
    string? CalculationNotes,
    string LegalDisclaimer,
    bool IsRedacted
);

public sealed record CalculateEndOfServiceRequest(
    string StaffMemberId,
    DateOnly TerminationDate,
    EndOfServiceReason Reason,
    decimal? LastMonthlySalaryOverride = null,
    decimal? UnusedLeaveDaysOverride = null,
    decimal UnpaidWagesAmount = 0m,
    decimal OtherAdjustments = 0m,
    string? Notes = null
);

public sealed record UpdateEndOfServiceClearanceRequest(
    bool CustodyCleared,
    bool FinanceCleared,
    bool HrCleared,
    bool SiteManagerCleared,
    string? ClearanceOverrideReason = null
);

internal static class EndOfServiceMapper
{
    public static EndOfServiceSettlementDto ToDto(
        EndOfServiceSettlement s,
        IIdEncryptionService enc,
        bool canViewSensitive
    ) =>
        new(
            enc.Encrypt(s.Id),
            s.SettlementNumber,
            enc.Encrypt(s.StaffMemberId),
            s.StaffMember?.EmployeeCode ?? string.Empty,
            s.StaffMember?.DisplayName ?? string.Empty,
            s.StaffMember?.JobTitle,
            s.HireDate,
            s.TerminationDate,
            s.Reason,
            s.ServiceYears,
            canViewSensitive ? s.LastMonthlySalary : null,
            canViewSensitive ? s.GratuityAmount : null,
            s.UnusedLeaveDays,
            canViewSensitive ? s.LeaveEncashmentAmount : null,
            canViewSensitive ? s.UnpaidWagesAmount : null,
            canViewSensitive ? s.OutstandingAdvanceDeduction : null,
            canViewSensitive ? s.UnappliedPenaltyDeduction : null,
            canViewSensitive ? s.OtherAdjustments : null,
            canViewSensitive ? s.NetSettlementAmount : null,
            s.Currency,
            s.Status,
            s.OutstandingCustodyCount,
            s.CustodyCleared,
            s.FinanceCleared,
            s.HrCleared,
            s.SiteManagerCleared,
            s.ClearanceOverrideReason,
            s.ApprovedBy,
            s.ApprovedAtUtc,
            s.FinalizedAtUtc,
            s.CalculationNotes,
            s.LegalDisclaimer,
            !canViewSensitive
        );
}

public sealed record CalculateEndOfServiceSettlementCommand(CalculateEndOfServiceRequest Request)
    : ICommand<EndOfServiceSettlementDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CalculateEndOfServiceSettlementCommandHandler(
    IEndOfServiceSettlementRepository repo,
    IStaffMemberRepository staffRepo,
    ICompensationRecordRepository compRepo,
    ILeaveBalanceRepository leaveRepo,
    IEmployeeAdvanceRepository advanceRepo,
    IEmployeePenaltyRepository penaltyRepo,
    IEmployeeCustodyRepository custodyRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CalculateEndOfServiceSettlementCommand, Result<EndOfServiceSettlementDto>>
{
    public async Task<Result<EndOfServiceSettlementDto>> Handle(
        CalculateEndOfServiceSettlementCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var staffId = enc.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue) return Error.Validation("InvalidStaffId", "Invalid employee ID.");
        var staff = await staffRepo.GetByIdAsync(staffId.Value, ct);
        if (staff is null || staff.TenantId != tenantId)
            return Error.NotFound("StaffNotFound", "Employee not found.");

        var hireDate = DateOnly.FromDateTime(staff.HireDate);
        if (req.TerminationDate < hireDate)
            return Error.Validation("InvalidTerminationDate", "Termination date cannot be earlier than hire date.");

        var existing = await repo.GetActiveByStaffMemberIdAsync(staff.Id, ct);
        if (existing is not null && existing.Status == EndOfServiceStatus.Finalized)
            return Error.Conflict("SettlementAlreadyFinalized", "A finalized end-of-service settlement already exists for this employee.");

        decimal lastSalary;
        if (req.LastMonthlySalaryOverride.HasValue && req.LastMonthlySalaryOverride.Value > 0m)
        {
            lastSalary = req.LastMonthlySalaryOverride.Value;
        }
        else
        {
            var rates = await compRepo.GetRatesForPeriodAsync([staff.Id], req.TerminationDate, req.TerminationDate, ct);
            var active = rates.OrderByDescending(r => r.EffectiveFrom).FirstOrDefault();
            lastSalary = active is null
                ? 0m
                : active.WageBasis == WageBasis.Daily
                    ? active.BaseRate * 30m
                    : active.WageBasis == WageBasis.Hourly
                        ? active.BaseRate * 240m
                        : active.BaseRate;
        }

        decimal unusedLeave;
        if (req.UnusedLeaveDaysOverride.HasValue)
        {
            unusedLeave = req.UnusedLeaveDaysOverride.Value;
        }
        else
        {
            var bal = await leaveRepo.GetByStaffAndYearAsync(staff.Id, req.TerminationDate.Year, ct);
            unusedLeave = Math.Max(0m, bal?.RemainingDays ?? 0m);
        }

        var advances = await advanceRepo.ListAsync(staff.Id, null, ct);
        var advanceDeduction = advances
            .Where(a => a.Status is EmployeeAdvanceStatus.Disbursed or EmployeeAdvanceStatus.Repaying)
            .Sum(a => a.RemainingBalance);

        var penalties = await penaltyRepo.ListAsync(staff.Id, EmployeePenaltyStatus.Approved, null, null, ct);
        var penaltyDeduction = penalties
            .Where(p => p.PenaltyType != EmployeePenaltyType.WarningOnly && p.PayrollRunId == null)
            .Sum(p => p.Amount);

        var custodyItems = await custodyRepo.ListAsync(staff.Id, null, null, true, ct);
        int outstandingCustody = custodyItems.Count;

        var calc = EgyptianEndOfServiceCalculator.Calculate(new EndOfServiceCalculationInput(
            hireDate,
            req.TerminationDate,
            req.Reason,
            lastSalary,
            unusedLeave,
            req.UnpaidWagesAmount,
            advanceDeduction,
            penaltyDeduction,
            req.OtherAdjustments
        ));

        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("end-of-service.approve");

        if (existing is not null)
        {
            existing.TerminationDate = req.TerminationDate;
            existing.Reason = req.Reason;
            existing.ServiceYears = calc.ServiceYears;
            existing.LastMonthlySalary = lastSalary;
            existing.GratuityAmount = calc.GratuityAmount;
            existing.UnusedLeaveDays = unusedLeave;
            existing.LeaveEncashmentAmount = calc.LeaveEncashmentAmount;
            existing.UnpaidWagesAmount = req.UnpaidWagesAmount;
            existing.OutstandingAdvanceDeduction = advanceDeduction;
            existing.UnappliedPenaltyDeduction = penaltyDeduction;
            existing.OtherAdjustments = req.OtherAdjustments;
            existing.NetSettlementAmount = calc.NetSettlementAmount;
            existing.OutstandingCustodyCount = outstandingCustody;
            existing.CustodyCleared = outstandingCustody == 0;
            existing.Status = EndOfServiceStatus.PendingClearance;
            existing.CalculationNotes = calc.CalculationNotes;
            existing.LegalDisclaimer = calc.LegalDisclaimer;
            existing.Notes = req.Notes?.Trim() ?? existing.Notes;
            await repo.UpdateAsync(existing, ct);
            await uow.SaveChangesAsync(ct);
            existing.StaffMember = staff;
            return EndOfServiceMapper.ToDto(existing, enc, canView);
        }

        var count = await repo.GetCountAsync(ct);
        var settlement = new EndOfServiceSettlement
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SettlementNumber = $"EOSB-{DateTime.UtcNow.Year}-{count + 1:D4}",
            StaffMemberId = staff.Id,
            StaffMember = staff,
            HireDate = hireDate,
            TerminationDate = req.TerminationDate,
            Reason = req.Reason,
            ServiceYears = calc.ServiceYears,
            LastMonthlySalary = lastSalary,
            GratuityAmount = calc.GratuityAmount,
            UnusedLeaveDays = unusedLeave,
            LeaveEncashmentAmount = calc.LeaveEncashmentAmount,
            UnpaidWagesAmount = req.UnpaidWagesAmount,
            OutstandingAdvanceDeduction = advanceDeduction,
            UnappliedPenaltyDeduction = penaltyDeduction,
            OtherAdjustments = req.OtherAdjustments,
            NetSettlementAmount = calc.NetSettlementAmount,
            Currency = "EGP",
            Status = EndOfServiceStatus.PendingClearance,
            OutstandingCustodyCount = outstandingCustody,
            CustodyCleared = outstandingCustody == 0,
            CalculationNotes = calc.CalculationNotes,
            LegalDisclaimer = calc.LegalDisclaimer,
            Notes = req.Notes?.Trim(),
        };

        await repo.AddAsync(settlement, ct);
        await uow.SaveChangesAsync(ct);
        return EndOfServiceMapper.ToDto(settlement, enc, canView);
    }
}

public sealed record UpdateEndOfServiceClearanceCommand(
    string Id,
    UpdateEndOfServiceClearanceRequest Request
) : ICommand<EndOfServiceSettlementDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateEndOfServiceClearanceCommandHandler(
    IEndOfServiceSettlementRepository repo,
    IEmployeeCustodyRepository custodyRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<UpdateEndOfServiceClearanceCommand, Result<EndOfServiceSettlementDto>>
{
    public async Task<Result<EndOfServiceSettlementDto>> Handle(
        UpdateEndOfServiceClearanceCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidId", "Invalid settlement ID.");
        var s = await repo.GetByIdAsync(id.Value, ct);
        if (s is null || s.TenantId != currentUser.TenantId)
            return Error.NotFound("NotFound", "Settlement not found.");
        if (s.Status is EndOfServiceStatus.Finalized or EndOfServiceStatus.Cancelled)
            return Error.Conflict("Locked", "Finalized or cancelled settlements cannot be modified.");

        var liveCustody = await custodyRepo.ListAsync(s.StaffMemberId, null, null, true, ct);
        s.OutstandingCustodyCount = liveCustody.Count;
        if (command.Request.CustodyCleared && liveCustody.Count > 0 && string.IsNullOrWhiteSpace(command.Request.ClearanceOverrideReason))
            return Error.Conflict(
                "UnreturnedCustody",
                $"Employee still has {liveCustody.Count} unreturned custody item(s). Return all assets first or provide an authorized override reason."
            );

        s.CustodyCleared = command.Request.CustodyCleared;
        s.FinanceCleared = command.Request.FinanceCleared;
        s.HrCleared = command.Request.HrCleared;
        s.SiteManagerCleared = command.Request.SiteManagerCleared;
        s.ClearanceOverrideReason = command.Request.ClearanceOverrideReason?.Trim();

        await repo.UpdateAsync(s, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("end-of-service.approve");
        return EndOfServiceMapper.ToDto(s, enc, canView);
    }
}

public sealed record ApproveEndOfServiceSettlementCommand(string Id)
    : ICommand<EndOfServiceSettlementDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ApproveEndOfServiceSettlementCommandHandler(
    IEndOfServiceSettlementRepository repo,
    IEmployeeCustodyRepository custodyRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ApproveEndOfServiceSettlementCommand, Result<EndOfServiceSettlementDto>>
{
    public async Task<Result<EndOfServiceSettlementDto>> Handle(
        ApproveEndOfServiceSettlementCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidId", "Invalid settlement ID.");
        var s = await repo.GetByIdAsync(id.Value, ct);
        if (s is null || s.TenantId != currentUser.TenantId)
            return Error.NotFound("NotFound", "Settlement not found.");
        if (s.Status is not (EndOfServiceStatus.Draft or EndOfServiceStatus.PendingClearance))
            return Error.Conflict("InvalidTransition", "Only draft or pending-clearance settlements can be approved.");

        var liveCustody = await custodyRepo.ListAsync(s.StaffMemberId, null, null, true, ct);
        s.OutstandingCustodyCount = liveCustody.Count;
        if (liveCustody.Count > 0 && string.IsNullOrWhiteSpace(s.ClearanceOverrideReason))
            return Error.Conflict(
                "UnreturnedCustody",
                $"Cannot approve settlement while {liveCustody.Count} custody item(s) remain unreturned."
            );

        if (!(s.CustodyCleared && s.FinanceCleared && s.HrCleared && s.SiteManagerCleared))
            return Error.Conflict(
                "ClearanceIncomplete",
                "All clearance items (Custody, Finance, HR, Site Manager) must be signed off before approval."
            );

        s.Status = EndOfServiceStatus.Approved;
        s.ApprovedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized";
        s.ApprovedAtUtc = DateTimeOffset.UtcNow;

        await repo.UpdateAsync(s, ct);
        await uow.SaveChangesAsync(ct);
        return EndOfServiceMapper.ToDto(s, enc, true);
    }
}

public sealed record FinalizeEndOfServiceSettlementCommand(string Id)
    : ICommand<EndOfServiceSettlementDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class FinalizeEndOfServiceSettlementCommandHandler(
    IEndOfServiceSettlementRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<FinalizeEndOfServiceSettlementCommand, Result<EndOfServiceSettlementDto>>
{
    public async Task<Result<EndOfServiceSettlementDto>> Handle(
        FinalizeEndOfServiceSettlementCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidId", "Invalid settlement ID.");
        var s = await repo.GetByIdAsync(id.Value, ct);
        if (s is null || s.TenantId != currentUser.TenantId)
            return Error.NotFound("NotFound", "Settlement not found.");
        if (s.Status != EndOfServiceStatus.Approved)
            return Error.Conflict("InvalidTransition", "Only approved settlements can be finalized.");

        s.Status = EndOfServiceStatus.Finalized;
        s.FinalizedAtUtc = DateTimeOffset.UtcNow;
        await repo.UpdateAsync(s, ct);
        await uow.SaveChangesAsync(ct);
        return EndOfServiceMapper.ToDto(s, enc, true);
    }
}

public sealed record CancelEndOfServiceSettlementCommand(string Id)
    : ICommand<EndOfServiceSettlementDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CancelEndOfServiceSettlementCommandHandler(
    IEndOfServiceSettlementRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CancelEndOfServiceSettlementCommand, Result<EndOfServiceSettlementDto>>
{
    public async Task<Result<EndOfServiceSettlementDto>> Handle(
        CancelEndOfServiceSettlementCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidId", "Invalid settlement ID.");
        var s = await repo.GetByIdAsync(id.Value, ct);
        if (s is null || s.TenantId != currentUser.TenantId)
            return Error.NotFound("NotFound", "Settlement not found.");
        if (s.Status == EndOfServiceStatus.Finalized)
            return Error.Conflict("AlreadyFinalized", "Finalized settlements cannot be cancelled.");

        s.Status = EndOfServiceStatus.Cancelled;
        await repo.UpdateAsync(s, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("end-of-service.approve");
        return EndOfServiceMapper.ToDto(s, enc, canView);
    }
}

public sealed record ListEndOfServiceSettlementsQuery(
    string? StaffMemberId = null,
    EndOfServiceStatus? Status = null
) : IQuery<Result<IReadOnlyList<EndOfServiceSettlementDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class ListEndOfServiceSettlementsQueryHandler(
    IEndOfServiceSettlementRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ListEndOfServiceSettlementsQuery, Result<IReadOnlyList<EndOfServiceSettlementDto>>>
{
    public async Task<Result<IReadOnlyList<EndOfServiceSettlementDto>>> Handle(
        ListEndOfServiceSettlementsQuery query,
        CancellationToken ct
    )
    {
        Guid? staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId)
            ? enc.TryDecrypt(query.StaffMemberId)
            : null;
        var list = await repo.ListAsync(staffId, query.Status, ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("end-of-service.approve");
        return list.Select(s => EndOfServiceMapper.ToDto(s, enc, canView)).ToList();
    }
}
