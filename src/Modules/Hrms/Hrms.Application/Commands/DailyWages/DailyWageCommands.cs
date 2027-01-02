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

namespace Hrms.Application.Commands.DailyWages;

internal static class DailyWageDtoMapper
{
    public static DailyWageEntryDto ToDto(
        DailyWageAttendanceEntry e,
        IIdEncryptionService enc,
        bool canViewSensitive
    ) =>
        new(
            enc.Encrypt(e.Id),
            enc.Encrypt(e.StaffMemberId),
            e.StaffMember?.EmployeeCode ?? string.Empty,
            e.StaffMember?.DisplayName ?? string.Empty,
            e.StaffMember?.TradeSpecialty,
            e.ProjectId.HasValue ? enc.Encrypt(e.ProjectId.Value) : null,
            e.Project?.Name,
            e.ConstructionSiteId.HasValue ? enc.Encrypt(e.ConstructionSiteId.Value) : null,
            e.ConstructionSite?.Name,
            e.WorkDate,
            e.PayableUnits,
            canViewSensitive ? e.DailyRate : null,
            e.OvertimeUnits,
            canViewSensitive ? e.OvertimeRate : null,
            canViewSensitive ? e.TotalAmount : null,
            e.Currency,
            e.Status,
            e.PayrollRunId.HasValue ? enc.Encrypt(e.PayrollRunId.Value) : null,
            e.ApprovedBy,
            e.ApprovedAtUtc,
            e.RejectionReason,
            e.Notes,
            !canViewSensitive
        );
}

public sealed record CreateDailyWageEntryCommand(CreateDailyWageEntryRequest Request)
    : ICommand<DailyWageEntryDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateDailyWageEntryCommandValidator
    : AbstractValidator<CreateDailyWageEntryCommand>
{
    public CreateDailyWageEntryCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty();
        RuleFor(x => x.Request.PayableUnits).GreaterThan(0m).LessThanOrEqualTo(3m);
        RuleFor(x => x.Request.OvertimeUnits).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(12m);
        RuleFor(x => x.Request.DailyRateOverride).GreaterThanOrEqualTo(0m).When(x => x.Request.DailyRateOverride.HasValue);
        RuleFor(x => x.Request.OvertimeRateOverride).GreaterThanOrEqualTo(0m).When(x => x.Request.OvertimeRateOverride.HasValue);
        RuleFor(x => x.Request.Notes).MaximumLength(500);
    }
}

public sealed class CreateDailyWageEntryCommandHandler(
    IDailyWageAttendanceEntryRepository repo,
    IStaffMemberRepository staffRepo,
    IHrmsProjectRepository projectRepo,
    IConstructionSiteRepository siteRepo,
    ICompensationRecordRepository compRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<CreateDailyWageEntryCommand, Result<DailyWageEntryDto>>
{
    public async Task<Result<DailyWageEntryDto>> Handle(
        CreateDailyWageEntryCommand command,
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

        Guid? projectId = null;
        HrmsProject? project = null;
        if (!string.IsNullOrWhiteSpace(req.ProjectId))
        {
            projectId = enc.TryDecrypt(req.ProjectId);
            if (!projectId.HasValue) return Error.Validation("InvalidProjectId", "Invalid project ID.");
            project = await projectRepo.GetByIdAsync(projectId.Value, ct);
            if (project is null || project.TenantId != tenantId)
                return Error.NotFound("ProjectNotFound", "Project not found.");
        }

        Guid? siteId = null;
        ConstructionSite? site = null;
        if (!string.IsNullOrWhiteSpace(req.ConstructionSiteId))
        {
            siteId = enc.TryDecrypt(req.ConstructionSiteId);
            if (!siteId.HasValue) return Error.Validation("InvalidSiteId", "Invalid site ID.");
            site = await siteRepo.GetByIdAsync(siteId.Value, ct);
            if (site is null || site.TenantId != tenantId)
                return Error.NotFound("SiteNotFound", "Construction site not found.");
            if (project is null)
            {
                projectId = site.ProjectId;
                project = site.Project;
            }
        }

        if (await repo.ExistsForStaffDateProjectAsync(staff.Id, req.WorkDate, projectId, null, ct))
            return Error.Conflict(
                "DuplicateDailyWageEntry",
                $"A daily-wage entry already exists for this worker on {req.WorkDate:yyyy-MM-dd} for this project."
            );

        decimal dailyRate;
        string currency = "EGP";
        if (req.DailyRateOverride.HasValue)
        {
            dailyRate = req.DailyRateOverride.Value;
        }
        else
        {
            var rates = await compRepo.GetRatesForPeriodAsync(
                [staff.Id],
                req.WorkDate,
                req.WorkDate,
                ct
            );
            var activeDaily = rates.FirstOrDefault(r => r.WageBasis == WageBasis.Daily);
            if (activeDaily is null)
                return Error.Validation(
                    "NoDailyRateConfigured",
                    "No active Daily compensation rate is configured for this worker. Specify a rate override or configure a Daily compensation record."
                );
            dailyRate = activeDaily.BaseRate;
            currency = string.IsNullOrWhiteSpace(activeDaily.Currency) ? "EGP" : activeDaily.Currency;
        }

        var overtimeRate = req.OvertimeRateOverride ?? Math.Round(dailyRate / 8m * 1.5m, 2);
        var total = Math.Round(
            (req.PayableUnits * dailyRate) + (req.OvertimeUnits * overtimeRate),
            2,
            MidpointRounding.AwayFromZero
        );

        var entry = new DailyWageAttendanceEntry
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff.Id,
            StaffMember = staff,
            ProjectId = projectId,
            Project = project,
            ConstructionSiteId = siteId,
            ConstructionSite = site,
            WorkDate = req.WorkDate,
            AttendanceRecordId = !string.IsNullOrWhiteSpace(req.AttendanceRecordId)
                ? enc.TryDecrypt(req.AttendanceRecordId)
                : null,
            PayableUnits = req.PayableUnits,
            DailyRate = dailyRate,
            OvertimeUnits = req.OvertimeUnits,
            OvertimeRate = overtimeRate,
            TotalAmount = total,
            Currency = currency,
            Status = DailyWageEntryStatus.Draft,
            Notes = req.Notes?.Trim(),
        };

        await repo.AddAsync(entry, ct);
        await uow.SaveChangesAsync(ct);

        bool canViewSensitive =
            currentUser.HasPermission("payroll.view-sensitive")
            || currentUser.HasPermission("compensation.view");
        return DailyWageDtoMapper.ToDto(entry, enc, canViewSensitive);
    }
}

public sealed record SubmitDailyWageEntryCommand(string Id)
    : ICommand<DailyWageEntryDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SubmitDailyWageEntryCommandHandler(
    IDailyWageAttendanceEntryRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<SubmitDailyWageEntryCommand, Result<DailyWageEntryDto>>
{
    public async Task<Result<DailyWageEntryDto>> Handle(
        SubmitDailyWageEntryCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidEntryId", "Invalid entry ID.");
        var entry = await repo.GetByIdAsync(id.Value, ct);
        if (entry is null || entry.TenantId != currentUser.TenantId)
            return Error.NotFound("EntryNotFound", "Daily-wage entry not found.");
        if (entry.Status != DailyWageEntryStatus.Draft)
            return Error.Conflict("InvalidTransition", "Only draft entries can be submitted.");

        entry.Status = DailyWageEntryStatus.Submitted;
        await repo.UpdateAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return DailyWageDtoMapper.ToDto(entry, enc, canView);
    }
}

public sealed record ApproveDailyWageEntryCommand(string Id)
    : ICommand<DailyWageEntryDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ApproveDailyWageEntryCommandHandler(
    IDailyWageAttendanceEntryRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ApproveDailyWageEntryCommand, Result<DailyWageEntryDto>>
{
    public async Task<Result<DailyWageEntryDto>> Handle(
        ApproveDailyWageEntryCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidEntryId", "Invalid entry ID.");
        var entry = await repo.GetByIdAsync(id.Value, ct);
        if (entry is null || entry.TenantId != currentUser.TenantId)
            return Error.NotFound("EntryNotFound", "Daily-wage entry not found.");
        if (entry.Status is not (DailyWageEntryStatus.Draft or DailyWageEntryStatus.Submitted))
            return Error.Conflict("InvalidTransition", "Only draft or submitted entries can be approved.");

        entry.Status = DailyWageEntryStatus.Approved;
        entry.ApprovedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized";
        entry.ApprovedAtUtc = DateTimeOffset.UtcNow;
        entry.RejectionReason = null;

        await repo.UpdateAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return DailyWageDtoMapper.ToDto(entry, enc, canView);
    }
}

public sealed record RejectDailyWageEntryCommand(string Id, RejectDailyWageEntryRequest Request)
    : ICommand<DailyWageEntryDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RejectDailyWageEntryCommandHandler(
    IDailyWageAttendanceEntryRepository repo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<RejectDailyWageEntryCommand, Result<DailyWageEntryDto>>
{
    public async Task<Result<DailyWageEntryDto>> Handle(
        RejectDailyWageEntryCommand command,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            return Error.Validation("ReasonRequired", "A rejection reason is required.");
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidEntryId", "Invalid entry ID.");
        var entry = await repo.GetByIdAsync(id.Value, ct);
        if (entry is null || entry.TenantId != currentUser.TenantId)
            return Error.NotFound("EntryNotFound", "Daily-wage entry not found.");
        if (entry.Status == DailyWageEntryStatus.PaidInPayroll)
            return Error.Conflict("AlreadyPaid", "Entries already paid in payroll cannot be rejected.");

        entry.Status = DailyWageEntryStatus.Rejected;
        entry.RejectionReason = command.Request.Reason.Trim();
        await repo.UpdateAsync(entry, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return DailyWageDtoMapper.ToDto(entry, enc, canView);
    }
}
