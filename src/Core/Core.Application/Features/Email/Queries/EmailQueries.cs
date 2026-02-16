using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Application.Features.Email.Queries;

// ═══════════════════════════════════════════════════════════
// DTOs
// ═══════════════════════════════════════════════════════════

public sealed record SentEmailResponse(
    string Id,
    string To,
    string Subject,
    string Body,
    string Status,
    DateTime CreatedAt,
    DateTime? SentAt,
    DateTime ScheduledAt,
    string? ErrorMessage,
    string SentByAdminId,
    string? TemplateKey,
    string RecipientType,
    string? Cc,
    string? Bcc,
    int RetryCount
);

public sealed record RecipientSearchResult(string Id, string Username, string? Email, string Type);

// ═══════════════════════════════════════════════════════════
// Queries
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Get paginated list of sent emails (audit trail)
/// </summary>
public sealed record GetSentEmailsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null
) : IQuery<PagedResult<SentEmailResponse>>;

// ═══════════════════════════════════════════════════════════
// Handlers
// ═══════════════════════════════════════════════════════════

public sealed class GetSentEmailsQueryHandler
    : IQueryHandler<GetSentEmailsQuery, PagedResult<SentEmailResponse>>
{
    private readonly ISentEmailLogRepository _repo;

    public GetSentEmailsQueryHandler(ISentEmailLogRepository repo) => _repo = repo;

    public async Task<Result<PagedResult<SentEmailResponse>>> Handle(
        GetSentEmailsQuery request,
        CancellationToken ct
    )
    {
        var (items, total) = await _repo.GetAllAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.Status,
            ct
        );

        var responses = items
            .Select(l => new SentEmailResponse(
                l.Id.ToString(),
                l.To,
                l.Subject,
                l.Body,
                l.Status.ToString(),
                l.CreatedAt,
                l.SentAt,
                l.ScheduledAt,
                l.ErrorMessage,
                l.SentByAdminId.ToString(),
                l.TemplateKey,
                l.RecipientType.ToString(),
                l.Cc,
                l.Bcc,
                l.RetryCount
            ))
            .ToList();

        return new PagedResult<SentEmailResponse>(responses, total, request.Page, request.PageSize);
    }
}
