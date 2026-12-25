using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.DailyWages;

public sealed record ForemanMusterCrewMemberDto(
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    WorkerCategory WorkerCategory,
    string? TradeSpecialty,
    string? SubcontractorName,
    decimal? DefaultDailyRate,
    string? ExistingEntryId,
    DailyWageEntryStatus? ExistingStatus,
    decimal ExistingPayableUnits,
    decimal ExistingOvertimeUnits,
    MusterAttendanceState SuggestedState,
    string? Notes
);

public sealed record ForemanMusterRowInput(
    string StaffMemberId,
    MusterAttendanceState State,
    decimal OvertimeUnits = 0m,
    decimal? DailyRateOverride = null,
    string? Notes = null
);

public sealed record SubmitForemanMusterRequest(
    string ProjectId,
    string ConstructionSiteId,
    DateOnly WorkDate,
    bool AutoSubmit,
    IReadOnlyList<ForemanMusterRowInput> Rows
);

public sealed record SubmitForemanMusterResultDto(
    string MusterBatchRef,
    int CreatedCount,
    int UpdatedCount,
    int AbsentSkippedCount,
    IReadOnlyList<DailyWageEntryDto> Entries
);

public sealed record GetForemanMusterCrewQuery(
    string ProjectId,
    string ConstructionSiteId,
    DateOnly WorkDate
) : IQuery<Result<IReadOnlyList<ForemanMusterCrewMemberDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetForemanMusterCrewQueryHandler(
    IProjectStaffAssignmentRepository assignmentRepo,
    IDailyWageAttendanceEntryRepository dailyWageRepo,
    ICompensationRecordRepository compRepo,
    IConstructionSiteRepository siteRepo,
    IStaffMemberRepository staffRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetForemanMusterCrewQuery, Result<IReadOnlyList<ForemanMusterCrewMemberDto>>>
{
    public async Task<Result<IReadOnlyList<ForemanMusterCrewMemberDto>>> Handle(
        GetForemanMusterCrewQuery query,
        CancellationToken ct
    )
    {
        var projectId = enc.TryDecrypt(query.ProjectId);
        var siteId = enc.TryDecrypt(query.ConstructionSiteId);
        if (!projectId.HasValue || !siteId.HasValue)
            return Error.Validation("InvalidId", "Invalid project or construction site ID.");

        var scopeCheck = await HrmsSiteScopeHelper.EnsureCanAccessSiteAsync(
            siteId.Value,
            currentUser,
            siteRepo,
            assignmentRepo,
            staffRepo,
            ct
        );
        if (scopeCheck.IsFailure) return scopeCheck.Error;

        var assignments = await assignmentRepo.ListAsync(projectId: projectId.Value, activeOnly: true, ct: ct);
        var siteCrew = assignments
            .Where(a =>
                a.IsActive
                && (!a.ConstructionSiteId.HasValue || a.ConstructionSiteId == siteId.Value)
                && a.StaffMember is not null
            )
            .GroupBy(a => a.StaffMemberId)
            .Select(g => g.First().StaffMember!)
            .OrderBy(s => s.EmployeeCode)
            .ToList();

        var existingEntries = await dailyWageRepo.ListAsync(
            projectId: projectId.Value,
            constructionSiteId: siteId.Value,
            startDate: query.WorkDate,
            endDate: query.WorkDate,
            ct: ct
        );
        var existingByStaff = existingEntries.ToDictionary(e => e.StaffMemberId);
        var staffIds = siteCrew.Select(s => s.Id).ToList();
        var rates = staffIds.Count > 0
            ? await compRepo.GetRatesForPeriodAsync(staffIds, query.WorkDate, query.WorkDate, ct)
            : [];
        bool canViewSensitive =
            currentUser.HasPermission("payroll.view-sensitive")
            || currentUser.HasPermission("compensation.view");

        var result = siteCrew.Select(s =>
        {
            existingByStaff.TryGetValue(s.Id, out var existing);
            var activeDaily = rates.FirstOrDefault(r =>
                r.StaffMemberId == s.Id && r.WageBasis == WageBasis.Daily
            );
            var suggested = existing is null
                ? MusterAttendanceState.Present
                : existing.PayableUnits >= 0.75m
                    ? MusterAttendanceState.Present
                    : MusterAttendanceState.HalfDay;

            return new ForemanMusterCrewMemberDto(
                enc.Encrypt(s.Id),
                s.EmployeeCode,
                s.DisplayName,
                s.WorkerCategory,
                s.TradeSpecialty,
                s.SubcontractorName,
                canViewSensitive ? (existing?.DailyRate ?? activeDaily?.BaseRate) : null,
                existing is not null ? enc.Encrypt(existing.Id) : null,
                existing?.Status,
                existing?.PayableUnits ?? 1m,
                existing?.OvertimeUnits ?? 0m,
                suggested,
                existing?.Notes
            );
        }).ToList();

        return result;
    }
}

public sealed record SubmitForemanMusterCommand(SubmitForemanMusterRequest Request)
    : ICommand<SubmitForemanMusterResultDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SubmitForemanMusterCommandHandler(
    IDailyWageAttendanceEntryRepository dailyWageRepo,
    IHrmsProjectRepository projectRepo,
    IConstructionSiteRepository siteRepo,
    IProjectStaffAssignmentRepository assignmentRepo,
    IStaffMemberRepository staffRepo,
    ICompensationRecordRepository compRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<SubmitForemanMusterCommand, Result<SubmitForemanMusterResultDto>>
{
    public async Task<Result<SubmitForemanMusterResultDto>> Handle(
        SubmitForemanMusterCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var projectId = enc.TryDecrypt(req.ProjectId);
        var siteId = enc.TryDecrypt(req.ConstructionSiteId);
        if (!projectId.HasValue || !siteId.HasValue)
            return Error.Validation("InvalidId", "Invalid project or construction site ID.");

        var scopeCheck = await HrmsSiteScopeHelper.EnsureCanAccessSiteAsync(
            siteId.Value,
            currentUser,
            siteRepo,
            assignmentRepo,
            staffRepo,
            ct
        );
        if (scopeCheck.IsFailure) return scopeCheck.Error;

        var project = await projectRepo.GetByIdAsync(projectId.Value, ct);
        var site = await siteRepo.GetByIdAsync(siteId.Value, ct);
        if (project is null || project.TenantId != tenantId || site is null || site.TenantId != tenantId)
            return Error.NotFound("SiteNotFound", "Project or construction site not found.");

        if (req.Rows is null || req.Rows.Count == 0)
            return Error.Validation("EmptyMuster", "At least one crew member row is required.");

        var batchRef = $"MUSTER-{req.WorkDate:yyyyMMdd}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 10000:D4}";
        int created = 0, updated = 0, skipped = 0;
        var saved = new List<DailyWageAttendanceEntry>();

        var existingList = await dailyWageRepo.ListAsync(
            projectId: project.Id,
            constructionSiteId: site.Id,
            startDate: req.WorkDate,
            endDate: req.WorkDate,
            ct: ct
        );
        var existingByStaff = existingList.ToDictionary(e => e.StaffMemberId);

        foreach (var row in req.Rows)
        {
            if (row.State == MusterAttendanceState.Absent)
            {
                skipped++;
                continue;
            }

            var staffId = enc.TryDecrypt(row.StaffMemberId);
            if (!staffId.HasValue) continue;
            var staff = await staffRepo.GetByIdAsync(staffId.Value, ct);
            if (staff is null || staff.TenantId != tenantId) continue;

            decimal units = row.State == MusterAttendanceState.HalfDay ? 0.5m : 1.0m;
            decimal dailyRate;
            string currency = "EGP";
            if (row.DailyRateOverride.HasValue && row.DailyRateOverride.Value > 0m)
            {
                dailyRate = row.DailyRateOverride.Value;
            }
            else
            {
                var rates = await compRepo.GetRatesForPeriodAsync([staff.Id], req.WorkDate, req.WorkDate, ct);
                var activeDaily = rates.FirstOrDefault(r => r.WageBasis == WageBasis.Daily);
                var activeMonthly = rates.FirstOrDefault(r => r.WageBasis == WageBasis.Monthly);
                if (activeDaily is not null)
                {
                    dailyRate = activeDaily.BaseRate;
                    currency = activeDaily.Currency;
                }
                else if (activeMonthly is not null)
                {
                    dailyRate = Math.Round(activeMonthly.BaseRate / 30m, 2, MidpointRounding.AwayFromZero);
                    currency = activeMonthly.Currency;
                }
                else
                {
                    dailyRate = 0m;
                }
            }

            var otRate = Math.Round(dailyRate / 8m * 1.5m, 2, MidpointRounding.AwayFromZero);
            var total = Math.Round(
                (units * dailyRate) + (Math.Max(0m, row.OvertimeUnits) * otRate),
                2,
                MidpointRounding.AwayFromZero
            );

            if (existingByStaff.TryGetValue(staff.Id, out var existing))
            {
                if (existing.Status is DailyWageEntryStatus.Approved or DailyWageEntryStatus.PaidInPayroll)
                    continue;

                var tracked = await dailyWageRepo.GetByIdAsync(existing.Id, ct);
                if (tracked is null) continue;
                tracked.PayableUnits = units;
                tracked.OvertimeUnits = Math.Max(0m, row.OvertimeUnits);
                tracked.DailyRate = dailyRate;
                tracked.OvertimeRate = otRate;
                tracked.TotalAmount = total;
                tracked.SubcontractorName = staff.SubcontractorName;
                tracked.MusterBatchRef = batchRef;
                tracked.Notes = row.Notes?.Trim() ?? tracked.Notes;
                if (req.AutoSubmit && tracked.Status == DailyWageEntryStatus.Draft)
                    tracked.Status = DailyWageEntryStatus.Submitted;
                saved.Add(tracked);
                updated++;
            }
            else
            {
                var entry = new DailyWageAttendanceEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StaffMemberId = staff.Id,
                    StaffMember = staff,
                    ProjectId = project.Id,
                    Project = project,
                    ConstructionSiteId = site.Id,
                    ConstructionSite = site,
                    WorkDate = req.WorkDate,
                    PayableUnits = units,
                    DailyRate = dailyRate,
                    OvertimeUnits = Math.Max(0m, row.OvertimeUnits),
                    OvertimeRate = otRate,
                    TotalAmount = total,
                    Currency = currency,
                    Status = req.AutoSubmit ? DailyWageEntryStatus.Submitted : DailyWageEntryStatus.Draft,
                    SubcontractorName = staff.SubcontractorName,
                    MusterBatchRef = batchRef,
                    Notes = row.Notes?.Trim(),
                };
                await dailyWageRepo.AddAsync(entry, ct);
                saved.Add(entry);
                created++;
            }
        }

        await uow.SaveChangesAsync(ct);

        bool canView =
            currentUser.HasPermission("payroll.view-sensitive")
            || currentUser.HasPermission("compensation.view");

        return new SubmitForemanMusterResultDto(
            batchRef,
            created,
            updated,
            skipped,
            saved.Select(e => DailyWageDtoMapper.ToDto(e, enc, canView)).ToList()
        );
    }
}
