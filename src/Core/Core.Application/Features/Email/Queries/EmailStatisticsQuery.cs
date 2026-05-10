using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Email.Queries;

// ═══════════════════════════════════════════════════════════
// DTO
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Email statistics aggregation DTO — counts by status + time-based breakdowns.
/// </summary>
public sealed record EmailStatisticsResponse(
    int TotalSent,
    int TotalFailed,
    int TotalPending,
    int TotalCancelled,
    int SentToday,
    int SentThisWeek,
    int SentThisMonth
);

// ═══════════════════════════════════════════════════════════
// Query
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Get email sending statistics (totals by status + time-based counts).
/// </summary>
public sealed record GetEmailStatisticsQuery() : IQuery<EmailStatisticsResponse>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class GetEmailStatisticsQueryHandler
    : IQueryHandler<GetEmailStatisticsQuery, EmailStatisticsResponse>
{
    private readonly ISentEmailLogRepository _repo;

    public GetEmailStatisticsQueryHandler(ISentEmailLogRepository repo) => _repo = repo;

    public async Task<Result<EmailStatisticsResponse>> Handle(
        GetEmailStatisticsQuery request,
        CancellationToken ct
    )
    {
        var counts = await _repo.GetStatisticsAsync(ct);

        return new EmailStatisticsResponse(
            TotalSent: counts.GetValueOrDefault("Sent"),
            TotalFailed: counts.GetValueOrDefault("Failed"),
            TotalPending: counts.GetValueOrDefault("Pending"),
            TotalCancelled: counts.GetValueOrDefault("Cancelled"),
            SentToday: counts.GetValueOrDefault("SentToday"),
            SentThisWeek: counts.GetValueOrDefault("SentThisWeek"),
            SentThisMonth: counts.GetValueOrDefault("SentThisMonth")
        );
    }
}
