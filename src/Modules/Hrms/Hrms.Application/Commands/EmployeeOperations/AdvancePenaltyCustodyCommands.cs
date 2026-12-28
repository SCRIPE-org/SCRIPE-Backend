using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EmployeeOperations;

internal static class EmployeeOperationsMapper
{
    public static EmployeeAdvanceDto ToDto(
        EmployeeAdvance a,
        IIdEncryptionService enc,
        bool canView
    ) =>
        new(
            enc.Encrypt(a.Id),
            a.AdvanceNumber,
            enc.Encrypt(a.StaffMemberId),
            a.StaffMember?.EmployeeCode ?? string.Empty,
            a.StaffMember?.DisplayName ?? string.Empty,
            canView ? a.PrincipalAmount : null,
            a.Currency,
            a.InstallmentCount,
            canView ? a.InstallmentAmount : null,
            canView ? a.RepaidAmount : null,
            canView ? a.RemainingBalance : null,
            a.FirstDeductionYear,
            a.FirstDeductionMonth,
            a.Reason,
            a.Status,
            a.ApprovedBy,
            a.ApprovedAtUtc,
            a.RejectionReason,
            a.DisbursedAtUtc,
            a.DisbursementReference,
            a.DisbursementMethod,
            a.Repayments
                .OrderBy(r => r.InstallmentNumber)
                .Select(r => new EmployeeAdvanceRepaymentDto(
                    enc.Encrypt(r.Id),
                    r.InstallmentNumber,
                    r.DueYear,
                    r.DueMonth,
                    canView ? r.ScheduledAmount : null,
                    canView ? r.PaidAmount : null,
                    r.Status,
                    r.PayrollRunId.HasValue ? enc.Encrypt(r.PayrollRunId.Value) : null,
                    r.PaidAtUtc,
                    r.Reference
                ))
                .ToList(),
            !canView
        );

    public static EmployeePenaltyDto ToDto(
        EmployeePenalty p,
        IIdEncryptionService enc,
        bool canView
    ) =>
        new(
            enc.Encrypt(p.Id),
            p.PenaltyNumber,
            enc.Encrypt(p.StaffMemberId),
            p.StaffMember?.EmployeeCode ?? string.Empty,
            p.StaffMember?.DisplayName ?? string.Empty,
            p.IncidentDate,
            p.PenaltyType,
            p.DaysDeducted,
            canView ? p.Amount : null,
            p.Currency,
            p.Reason,
            p.PolicyReference,
            p.ApplyYear,
            p.ApplyMonth,
            p.Status,
            p.ApprovedBy,
            p.ApprovedAtUtc,
            p.RejectionReason,
            p.PayrollRunId.HasValue ? enc.Encrypt(p.PayrollRunId.Value) : null,
            !canView
        );

    public static EmployeeCustodyDto ToDto(EmployeeCustody c, IIdEncryptionService enc) =>
        new(
            enc.Encrypt(c.Id),
            c.CustodyNumber,
            enc.Encrypt(c.StaffMemberId),
            c.StaffMember?.EmployeeCode ?? string.Empty,
            c.StaffMember?.DisplayName ?? string.Empty,
            c.ProjectId.HasValue ? enc.Encrypt(c.ProjectId.Value) : null,
            c.Project?.Name,
            c.ConstructionSiteId.HasValue ? enc.Encrypt(c.ConstructionSiteId.Value) : null,
            c.ConstructionSite?.Name,
            c.AssetCategory,
            c.AssetName,
            c.AssetCode,
            c.SerialNumber,
            c.EstimatedValue,
            c.Currency,
            c.IssuedDate,
            c.ExpectedReturnDate,
            c.ConditionAtIssue,
            c.Status,
            c.ReturnedDate,
            c.ConditionAtReturn,
            c.ReturnNotes
        );
}

// ── ADVANCES ─────────────────────────────────────────────────────────
public sealed record CreateEmployeeAdvanceCommand(CreateEmployeeAdvanceRequest Request)
    : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateEmployeeAdvanceCommandValidator
    : AbstractValidator<CreateEmployeeAdvanceCommand>
{
    public CreateEmployeeAdvanceCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty();
        RuleFor(x => x.Request.PrincipalAmount).GreaterThan(0m).LessThanOrEqualTo(5_000_000m);
        RuleFor(x => x.Request.InstallmentCount).InclusiveBetween(1, 60);
        RuleFor(x => x.Request.FirstDeductionYear).InclusiveBetween(2020, 2100);
        RuleFor(x => x.Request.FirstDeductionMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.Request.Reason).MaximumLength(500);
    }
}

public sealed class CreateEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CreateEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        CreateEmployeeAdvanceCommand command,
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

        var count = await repo.GetCountAsync(ct);
        var installmentAmt = Math.Round(
            req.PrincipalAmount / req.InstallmentCount,
            2,
            MidpointRounding.AwayFromZero
        );

        var advance = new EmployeeAdvance
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AdvanceNumber = $"ADV-{DateTime.UtcNow.Year}-{count + 1:D4}",
            StaffMemberId = staff.Id,
            StaffMember = staff,
            PrincipalAmount = req.PrincipalAmount,
            Currency = string.IsNullOrWhiteSpace(req.Currency) ? "EGP" : req.Currency.Trim().ToUpperInvariant(),
            InstallmentCount = req.InstallmentCount,
            InstallmentAmount = installmentAmt,
            RepaidAmount = 0m,
            RemainingBalance = req.PrincipalAmount,
            FirstDeductionYear = req.FirstDeductionYear,
            FirstDeductionMonth = req.FirstDeductionMonth,
            Reason = req.Reason?.Trim(),
            Status = EmployeeAdvanceStatus.Draft,
        };

        await repo.AddAsync(advance, ct);
        await uow.SaveChangesAsync(ct);

        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("employee-advances.approve") || currentUser.HasPermission("employee-advances.view");
        return EmployeeOperationsMapper.ToDto(advance, enc, canView);
    }
}

public sealed record SubmitEmployeeAdvanceCommand(string Id)
    : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SubmitEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<SubmitEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        SubmitEmployeeAdvanceCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAdvanceId", "Invalid advance ID.");
        var adv = await repo.GetByIdAsync(id.Value, ct);
        if (adv is null || adv.TenantId != currentUser.TenantId)
            return Error.NotFound("AdvanceNotFound", "Employee advance not found.");
        if (adv.Status != EmployeeAdvanceStatus.Draft)
            return Error.Conflict("InvalidTransition", "Only draft advances can be submitted.");
        adv.Status = EmployeeAdvanceStatus.Submitted;
        await repo.UpdateAsync(adv, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(adv, enc, true);
    }
}

public sealed record ApproveEmployeeAdvanceCommand(string Id)
    : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ApproveEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ApproveEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        ApproveEmployeeAdvanceCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAdvanceId", "Invalid advance ID.");
        var adv = await repo.GetByIdAsync(id.Value, ct);
        if (adv is null || adv.TenantId != currentUser.TenantId)
            return Error.NotFound("AdvanceNotFound", "Employee advance not found.");
        if (adv.Status is not (EmployeeAdvanceStatus.Draft or EmployeeAdvanceStatus.Submitted))
            return Error.Conflict("InvalidTransition", "Only draft or submitted advances can be approved.");
        adv.Status = EmployeeAdvanceStatus.Approved;
        adv.ApprovedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized";
        adv.ApprovedAtUtc = DateTimeOffset.UtcNow;
        adv.RejectionReason = null;
        await repo.UpdateAsync(adv, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(adv, enc, true);
    }
}

public sealed record RejectEmployeeAdvanceCommand(string Id, RejectEmployeeAdvanceRequest Request)
    : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RejectEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<RejectEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        RejectEmployeeAdvanceCommand command,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            return Error.Validation("ReasonRequired", "Rejection reason is required.");
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAdvanceId", "Invalid advance ID.");
        var adv = await repo.GetByIdAsync(id.Value, ct);
        if (adv is null || adv.TenantId != currentUser.TenantId)
            return Error.NotFound("AdvanceNotFound", "Employee advance not found.");
        if (adv.Status is not (EmployeeAdvanceStatus.Draft or EmployeeAdvanceStatus.Submitted))
            return Error.Conflict("InvalidTransition", "Only draft or submitted advances can be rejected.");
        adv.Status = EmployeeAdvanceStatus.Rejected;
        adv.RejectionReason = command.Request.Reason.Trim();
        await repo.UpdateAsync(adv, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(adv, enc, true);
    }
}

public sealed record DisburseEmployeeAdvanceCommand(
    string Id,
    DisburseEmployeeAdvanceRequest Request
) : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DisburseEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<DisburseEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        DisburseEmployeeAdvanceCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAdvanceId", "Invalid advance ID.");
        var adv = await repo.GetByIdAsync(id.Value, ct);
        if (adv is null || adv.TenantId != currentUser.TenantId)
            return Error.NotFound("AdvanceNotFound", "Employee advance not found.");
        if (adv.Status != EmployeeAdvanceStatus.Approved)
            return Error.Conflict("InvalidTransition", "Only approved advances can be disbursed.");

        adv.Status = EmployeeAdvanceStatus.Disbursed;
        adv.DisbursedAtUtc = DateTimeOffset.UtcNow;
        adv.DisbursementReference = command.Request.DisbursementReference?.Trim();
        adv.DisbursementMethod = command.Request.DisbursementMethod?.Trim() ?? "BankTransfer";

        // Generate penny-exact installment schedule
        var dueDate = new DateTime(adv.FirstDeductionYear, adv.FirstDeductionMonth, 1);
        decimal remaining = adv.PrincipalAmount;
        var repayments = new List<EmployeeAdvanceRepayment>(adv.InstallmentCount);
        for (int i = 1; i <= adv.InstallmentCount; i++)
        {
            var isLast = i == adv.InstallmentCount;
            var amt = isLast
                ? remaining
                : Math.Round(adv.PrincipalAmount / adv.InstallmentCount, 2, MidpointRounding.AwayFromZero);
            remaining -= amt;
            repayments.Add(new EmployeeAdvanceRepayment
            {
                Id = Guid.NewGuid(),
                TenantId = adv.TenantId,
                EmployeeAdvanceId = adv.Id,
                InstallmentNumber = i,
                DueYear = dueDate.Year,
                DueMonth = dueDate.Month,
                ScheduledAmount = amt,
                PaidAmount = 0m,
                Status = AdvanceRepaymentStatus.Scheduled,
            });
            dueDate = dueDate.AddMonths(1);
        }

        // Entity adv is already tracked by GetByIdAsync; explicitly AddRange repayments so EF emits INSERT (not UPDATE).
        await repo.AddRepaymentsAsync(repayments, ct);
        await uow.SaveChangesAsync(ct);
        foreach (var r in repayments)
            adv.Repayments.Add(r);
        return EmployeeOperationsMapper.ToDto(adv, enc, true);
    }
}

public sealed record CancelEmployeeAdvanceCommand(string Id)
    : ICommand<EmployeeAdvanceDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CancelEmployeeAdvanceCommandHandler(
    IEmployeeAdvanceRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CancelEmployeeAdvanceCommand, Result<EmployeeAdvanceDto>>
{
    public async Task<Result<EmployeeAdvanceDto>> Handle(
        CancelEmployeeAdvanceCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAdvanceId", "Invalid advance ID.");
        var adv = await repo.GetByIdAsync(id.Value, ct);
        if (adv is null || adv.TenantId != currentUser.TenantId)
            return Error.NotFound("AdvanceNotFound", "Employee advance not found.");
        if (adv.Status is EmployeeAdvanceStatus.Disbursed or EmployeeAdvanceStatus.Repaying or EmployeeAdvanceStatus.Settled)
            return Error.Conflict("AlreadyDisbursed", "Disbursed or repaid advances cannot be cancelled.");
        adv.Status = EmployeeAdvanceStatus.Cancelled;
        await repo.UpdateAsync(adv, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(adv, enc, true);
    }
}

// ── PENALTIES ────────────────────────────────────────────────────────
public sealed record CreateEmployeePenaltyCommand(CreateEmployeePenaltyRequest Request)
    : ICommand<EmployeePenaltyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateEmployeePenaltyCommandValidator
    : AbstractValidator<CreateEmployeePenaltyCommand>
{
    public CreateEmployeePenaltyCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty();
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Request.Amount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.Request.DaysDeducted).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(30m);
        RuleFor(x => x.Request.ApplyYear).InclusiveBetween(2020, 2100);
        RuleFor(x => x.Request.ApplyMonth).InclusiveBetween(1, 12);
    }
}

public sealed class CreateEmployeePenaltyCommandHandler(
    IEmployeePenaltyRepository repo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CreateEmployeePenaltyCommand, Result<EmployeePenaltyDto>>
{
    public async Task<Result<EmployeePenaltyDto>> Handle(
        CreateEmployeePenaltyCommand command,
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

        if (req.PenaltyType != EmployeePenaltyType.WarningOnly && req.Amount <= 0m)
            return Error.Validation("AmountRequired", "Financial penalties must have a positive deduction amount.");

        var count = await repo.GetCountAsync(ct);
        var penalty = new EmployeePenalty
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PenaltyNumber = $"PEN-{DateTime.UtcNow.Year}-{count + 1:D4}",
            StaffMemberId = staff.Id,
            StaffMember = staff,
            IncidentDate = req.IncidentDate,
            PenaltyType = req.PenaltyType,
            DaysDeducted = req.DaysDeducted,
            Amount = req.PenaltyType == EmployeePenaltyType.WarningOnly ? 0m : req.Amount,
            Currency = string.IsNullOrWhiteSpace(req.Currency) ? "EGP" : req.Currency.Trim().ToUpperInvariant(),
            Reason = req.Reason.Trim(),
            PolicyReference = req.PolicyReference?.Trim(),
            ApplyYear = req.ApplyYear,
            ApplyMonth = req.ApplyMonth,
            Status = EmployeePenaltyStatus.Draft,
        };

        await repo.AddAsync(penalty, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(penalty, enc, true);
    }
}

public sealed record ApproveEmployeePenaltyCommand(string Id)
    : ICommand<EmployeePenaltyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ApproveEmployeePenaltyCommandHandler(
    IEmployeePenaltyRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ApproveEmployeePenaltyCommand, Result<EmployeePenaltyDto>>
{
    public async Task<Result<EmployeePenaltyDto>> Handle(
        ApproveEmployeePenaltyCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidPenaltyId", "Invalid penalty ID.");
        var p = await repo.GetByIdAsync(id.Value, ct);
        if (p is null || p.TenantId != currentUser.TenantId)
            return Error.NotFound("PenaltyNotFound", "Employee penalty not found.");
        if (p.Status is not (EmployeePenaltyStatus.Draft or EmployeePenaltyStatus.Submitted))
            return Error.Conflict("InvalidTransition", "Only draft or submitted penalties can be approved.");
        p.Status = EmployeePenaltyStatus.Approved;
        p.ApprovedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized";
        p.ApprovedAtUtc = DateTimeOffset.UtcNow;
        p.RejectionReason = null;
        await repo.UpdateAsync(p, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(p, enc, true);
    }
}

public sealed record RejectEmployeePenaltyCommand(string Id, RejectEmployeePenaltyRequest Request)
    : ICommand<EmployeePenaltyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RejectEmployeePenaltyCommandHandler(
    IEmployeePenaltyRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<RejectEmployeePenaltyCommand, Result<EmployeePenaltyDto>>
{
    public async Task<Result<EmployeePenaltyDto>> Handle(
        RejectEmployeePenaltyCommand command,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            return Error.Validation("ReasonRequired", "Rejection reason is required.");
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidPenaltyId", "Invalid penalty ID.");
        var p = await repo.GetByIdAsync(id.Value, ct);
        if (p is null || p.TenantId != currentUser.TenantId)
            return Error.NotFound("PenaltyNotFound", "Employee penalty not found.");
        if (p.Status == EmployeePenaltyStatus.AppliedInPayroll)
            return Error.Conflict("AlreadyApplied", "Penalties already applied in payroll cannot be rejected.");
        p.Status = EmployeePenaltyStatus.Rejected;
        p.RejectionReason = command.Request.Reason.Trim();
        await repo.UpdateAsync(p, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(p, enc, true);
    }
}

public sealed record WaiveEmployeePenaltyCommand(string Id, RejectEmployeePenaltyRequest Request)
    : ICommand<EmployeePenaltyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class WaiveEmployeePenaltyCommandHandler(
    IEmployeePenaltyRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<WaiveEmployeePenaltyCommand, Result<EmployeePenaltyDto>>
{
    public async Task<Result<EmployeePenaltyDto>> Handle(
        WaiveEmployeePenaltyCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidPenaltyId", "Invalid penalty ID.");
        var p = await repo.GetByIdAsync(id.Value, ct);
        if (p is null || p.TenantId != currentUser.TenantId)
            return Error.NotFound("PenaltyNotFound", "Employee penalty not found.");
        if (p.Status == EmployeePenaltyStatus.AppliedInPayroll)
            return Error.Conflict("AlreadyApplied", "Penalties already applied in payroll cannot be waived.");
        p.Status = EmployeePenaltyStatus.Waived;
        p.RejectionReason = command.Request.Reason?.Trim();
        await repo.UpdateAsync(p, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(p, enc, true);
    }
}

// ── CUSTODY ──────────────────────────────────────────────────────────
public sealed record IssueEmployeeCustodyCommand(IssueEmployeeCustodyRequest Request)
    : ICommand<EmployeeCustodyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class IssueEmployeeCustodyCommandValidator
    : AbstractValidator<IssueEmployeeCustodyCommand>
{
    public IssueEmployeeCustodyCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty();
        RuleFor(x => x.Request.AssetCategory).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Request.AssetName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.AssetCode).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Request.SerialNumber).MaximumLength(120);
        RuleFor(x => x.Request.EstimatedValue).GreaterThanOrEqualTo(0m).When(x => x.Request.EstimatedValue.HasValue);
    }
}

public sealed class IssueEmployeeCustodyCommandHandler(
    IEmployeeCustodyRepository repo,
    IStaffMemberRepository staffRepo,
    IHrmsProjectRepository projectRepo,
    IConstructionSiteRepository siteRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<IssueEmployeeCustodyCommand, Result<EmployeeCustodyDto>>
{
    public async Task<Result<EmployeeCustodyDto>> Handle(
        IssueEmployeeCustodyCommand command,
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

        HrmsProject? project = null;
        if (!string.IsNullOrWhiteSpace(req.ProjectId))
        {
            var pid = enc.TryDecrypt(req.ProjectId);
            if (!pid.HasValue)
                return Error.Validation("InvalidProjectId", "Invalid project ID.");
            project = await projectRepo.GetByIdAsync(pid.Value, ct);
            if (project is null || project.IsDeleted || project.TenantId != tenantId)
                return Error.NotFound("ProjectNotFound", "Project not found.");
        }

        ConstructionSite? site = null;
        if (!string.IsNullOrWhiteSpace(req.ConstructionSiteId))
        {
            var sid = enc.TryDecrypt(req.ConstructionSiteId);
            if (!sid.HasValue)
                return Error.Validation("InvalidSiteId", "Invalid construction site ID.");
            site = await siteRepo.GetByIdAsync(sid.Value, ct);
            if (site is null || site.IsDeleted || site.TenantId != tenantId)
                return Error.NotFound("SiteNotFound", "Construction site not found.");
        }

        var count = await repo.GetCountAsync(ct);
        var custody = new EmployeeCustody
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CustodyNumber = $"CST-{DateTime.UtcNow.Year}-{count + 1:D4}",
            StaffMemberId = staff.Id,
            StaffMember = staff,
            ProjectId = project?.Id,
            Project = project,
            ConstructionSiteId = site?.Id,
            ConstructionSite = site,
            AssetCategory = req.AssetCategory.Trim(),
            AssetName = req.AssetName.Trim(),
            AssetCode = req.AssetCode.Trim().ToUpperInvariant(),
            SerialNumber = req.SerialNumber?.Trim(),
            EstimatedValue = req.EstimatedValue,
            Currency = string.IsNullOrWhiteSpace(req.Currency) ? "EGP" : req.Currency.Trim().ToUpperInvariant(),
            IssuedDate = req.IssuedDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : req.IssuedDate,
            ExpectedReturnDate = req.ExpectedReturnDate,
            ConditionAtIssue = req.ConditionAtIssue?.Trim() ?? "Good",
            Status = EmployeeCustodyStatus.Issued,
            Notes = req.Notes?.Trim(),
        };

        await repo.AddAsync(custody, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(custody, enc);
    }
}

public sealed record ReturnEmployeeCustodyCommand(string Id, ReturnEmployeeCustodyRequest Request)
    : ICommand<EmployeeCustodyDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ReturnEmployeeCustodyCommandHandler(
    IEmployeeCustodyRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ReturnEmployeeCustodyCommand, Result<EmployeeCustodyDto>>
{
    public async Task<Result<EmployeeCustodyDto>> Handle(
        ReturnEmployeeCustodyCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidCustodyId", "Invalid custody ID.");
        var c = await repo.GetByIdAsync(id.Value, ct);
        if (c is null || c.TenantId != currentUser.TenantId)
            return Error.NotFound("CustodyNotFound", "Custody record not found.");
        if (c.Status != EmployeeCustodyStatus.Issued)
            return Error.Conflict("AlreadyClosed", "Only issued custody items can be returned or marked closed.");

        var retDate = command.Request.ReturnedDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : command.Request.ReturnedDate;
        if (retDate < c.IssuedDate)
            return Error.Validation("InvalidReturnDate", "Return date cannot be earlier than issue date.");

        c.Status = command.Request.Outcome == EmployeeCustodyStatus.Issued
            ? EmployeeCustodyStatus.Returned
            : command.Request.Outcome;
        c.ReturnedDate = retDate;
        c.ConditionAtReturn = command.Request.ConditionAtReturn?.Trim();
        c.ReturnNotes = command.Request.ReturnNotes?.Trim();

        await repo.UpdateAsync(c, ct);
        await uow.SaveChangesAsync(ct);
        return EmployeeOperationsMapper.ToDto(c, enc);
    }
}
