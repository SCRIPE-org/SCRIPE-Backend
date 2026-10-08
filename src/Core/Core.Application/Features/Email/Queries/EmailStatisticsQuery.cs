using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Email.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// DTO
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Email statistics aggregation DTO â€” counts by status + time-based breakdowns.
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

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Query
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Get email sending statistics (totals by status + time-based counts).
/// </summary>
public sealed record GetEmailStatisticsQuery() : IQuery<Result<EmailStatisticsResponse>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Handler
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetEmailStatisticsQueryHandler type.
/// </summary>
public sealed class GetEmailStatisticsQueryHandler
    : IRequestHandler<GetEmailStatisticsQuery, Result<EmailStatisticsResponse>>
{
    private readonly ISentEmailLogRepository _repo;

    public GetEmailStatisticsQueryHandler(ISentEmailLogRepository repo) => _repo = repo;

    public async Task<Result<EmailStatisticsResponse>> Handle(
        GetEmailStatisticsQuery request,
        CancellationToken cancellationToken
    )
    {
        var counts = await _repo.GetStatisticsAsync(cancellationToken);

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
