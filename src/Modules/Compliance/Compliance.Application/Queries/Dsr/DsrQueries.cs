using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Dsr;

// ── Get DSR List ───────────────────────────────────────────────────────────────

public record GetDsrListQuery(
    Guid? TenantId,
    DsrStatus? Status,
    DsrRequestType? RequestType,
    int Page,
    int PageSize,
    string? Search
) : IQuery<PagedResult<DsrListResponse>>;

public class GetDsrListQueryHandler(IDataSubjectRequestRepository dsrRepo)
    : IQueryHandler<GetDsrListQuery, PagedResult<DsrListResponse>>
{
    public async Task<Result<PagedResult<DsrListResponse>>> Handle(GetDsrListQuery request, CancellationToken ct)
    {
        var allItems = await dsrRepo.FindAsync(dsr =>
            (!request.TenantId.HasValue || dsr.TenantId == request.TenantId) &&
            (!request.Status.HasValue || dsr.Status == request.Status) &&
            (!request.RequestType.HasValue || dsr.RequestType == request.RequestType) &&
            (string.IsNullOrEmpty(request.Search) || dsr.SubjectEmail.Contains(request.Search)), ct);

        var total = allItems.Count;
        var ordered = allItems.OrderByDescending(d => d.CreatedAt);
        var paged = ordered
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize);

        var responses = paged.Select(dsr => new DsrListResponse(
            Id: dsr.Id.ToString(),
            SubjectEmail: dsr.SubjectEmail,
            SubjectType: dsr.SubjectType,
            RequestType: dsr.RequestType,
            Status: dsr.Status,
            RegulationCode: dsr.RegulationProfile?.Code ?? string.Empty,
            Deadline: dsr.Deadline,
            DaysRemaining: Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
            SlaPercent: CalculateSlaPercent(dsr.CreatedAt, dsr.Deadline),
            CreatedAt: dsr.CreatedAt
        )).ToList();

        return Result.Success<PagedResult<DsrListResponse>>(
            new PagedResult<DsrListResponse>(responses, total, request.Page, request.PageSize));
    }

    private static int CalculateSlaPercent(DateTime createdAt, DateTime deadline)
    {
        var total = (deadline - createdAt).TotalMinutes;
        var elapsed = (DateTime.UtcNow - createdAt).TotalMinutes;
        return total <= 0 ? 100 : (int)Math.Min(100, elapsed / total * 100);
    }
}

// ── Get DSR By ID ──────────────────────────────────────────────────────────────

public record GetDsrByIdQuery(Guid DsrId) : IQuery<DsrDetailResponse>;

public class GetDsrByIdQueryHandler(IDataSubjectRequestRepository dsrRepo)
    : IQueryHandler<GetDsrByIdQuery, DsrDetailResponse>
{
    public async Task<Result<DsrDetailResponse>> Handle(GetDsrByIdQuery request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetWithHistoryAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure<DsrDetailResponse>(Error.NotFound("DSR not found"));

        var totalDays = (dsr.Deadline - dsr.CreatedAt).TotalDays;
        var elapsedDays = (DateTime.UtcNow - dsr.CreatedAt).TotalDays;
        var slaPercent = totalDays <= 0 ? 100 : (int)Math.Min(100, elapsedDays / totalDays * 100);

        var response = new DsrDetailResponse(
            Id: dsr.Id.ToString(),
            SubjectEmail: dsr.SubjectEmail,
            SubjectType: dsr.SubjectType,
            RequestType: dsr.RequestType,
            Status: dsr.Status,
            RegulationCode: dsr.RegulationProfile?.Code ?? string.Empty,
            DsrDeadlineDays: dsr.RegulationProfile?.DsrDeadlineDays ?? 30,
            Deadline: dsr.Deadline,
            DaysRemaining: Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
            SlaPercent: slaPercent,
            AssignedToAdminId: dsr.AssignedToAdminId?.ToString(),
            Resolution: dsr.Resolution,
            ExportFileUrl: dsr.ExportFileUrl,
            CompletedAt: dsr.CompletedAt,
            ErasureConfirmed: dsr.ErasureConfirmed,
            ErasureExecuteAfter: dsr.ErasureExecuteAfter,
            RequesterNotes: dsr.RequesterNotes,
            StatusHistory: dsr.StatusHistory.OrderBy(h => h.OccurredAt).Select(h => new DsrStatusHistoryResponse(
                h.FromStatus, h.ToStatus, h.ChangedByAdminId?.ToString(), h.Notes, h.OccurredAt)).ToList(),
            ModuleExecutions: dsr.ModuleExecutions.Select(m => new DsrModuleExecutionResponse(
                m.ModuleName, m.IsCompleted, m.ProcessedCount, m.ErrorMessage, m.RetryCount, m.CompletedAt)).ToList()
        );

        return Result.Success<DsrDetailResponse>(response);
    }
}
