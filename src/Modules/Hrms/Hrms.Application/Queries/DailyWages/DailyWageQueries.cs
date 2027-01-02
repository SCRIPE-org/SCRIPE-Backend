using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Commands.DailyWages;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.DailyWages;

public sealed record GetDailyWageEntriesQuery(
    string? StaffMemberId = null,
    string? ProjectId = null,
    string? ConstructionSiteId = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    DailyWageEntryStatus? Status = null
) : IQuery<Result<IReadOnlyList<DailyWageEntryDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetDailyWageEntriesQueryHandler(
    IDailyWageAttendanceEntryRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetDailyWageEntriesQuery, Result<IReadOnlyList<DailyWageEntryDto>>>
{
    public async Task<Result<IReadOnlyList<DailyWageEntryDto>>> Handle(
        GetDailyWageEntriesQuery query,
        CancellationToken ct
    )
    {
        var staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId) ? enc.TryDecrypt(query.StaffMemberId) : null;
        var projectId = !string.IsNullOrWhiteSpace(query.ProjectId) ? enc.TryDecrypt(query.ProjectId) : null;
        var siteId = !string.IsNullOrWhiteSpace(query.ConstructionSiteId) ? enc.TryDecrypt(query.ConstructionSiteId) : null;
        var entries = await repo.ListAsync(
            staffId,
            projectId,
            siteId,
            query.StartDate,
            query.EndDate,
            query.Status,
            ct
        );
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return entries.Select(e => DailyWageDtoMapper.ToDto(e, enc, canView)).ToList();
    }
}

public sealed record GetDailyWageSummaryQuery(
    string? ProjectId = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null
) : IQuery<Result<DailyWageSummaryDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetDailyWageSummaryQueryHandler(
    IDailyWageAttendanceEntryRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetDailyWageSummaryQuery, Result<DailyWageSummaryDto>>
{
    public async Task<Result<DailyWageSummaryDto>> Handle(
        GetDailyWageSummaryQuery query,
        CancellationToken ct
    )
    {
        var projectId = !string.IsNullOrWhiteSpace(query.ProjectId) ? enc.TryDecrypt(query.ProjectId) : null;
        var entries = await repo.ListAsync(null, projectId, null, query.StartDate, query.EndDate, null, ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        var active = entries.Where(e => e.Status != DailyWageEntryStatus.Rejected).ToList();
        return new DailyWageSummaryDto(
            active.Count,
            active.Count(e => e.Status == DailyWageEntryStatus.Approved),
            active.Count(e => e.Status is DailyWageEntryStatus.Draft or DailyWageEntryStatus.Submitted),
            active.Count(e => e.Status == DailyWageEntryStatus.PaidInPayroll),
            active.Sum(e => e.PayableUnits),
            active.Sum(e => e.OvertimeUnits),
            canView ? active.Sum(e => e.TotalAmount) : null,
            active.FirstOrDefault()?.Currency ?? "EGP",
            !canView
        );
    }
}
