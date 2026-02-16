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
    string? RecipientId,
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
    string? Status = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IQuery<PagedResult<SentEmailResponse>>;

/// <summary>
/// Get a single sent email by ID
/// </summary>
public sealed record GetSentEmailByIdQuery(string Id) : IQuery<SentEmailResponse>;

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
            request.FromDate,
            request.ToDate,
            ct
        );

        var responses = items.Select(l => l.MapToResponse()).ToList();

        return new PagedResult<SentEmailResponse>(responses, total, request.Page, request.PageSize);
    }
}

public sealed class GetSentEmailByIdQueryHandler
    : IQueryHandler<GetSentEmailByIdQuery, SentEmailResponse>
{
    private readonly ISentEmailLogRepository _repo;

    public GetSentEmailByIdQueryHandler(ISentEmailLogRepository repo) => _repo = repo;

    public async Task<Result<SentEmailResponse>> Handle(
        GetSentEmailByIdQuery request,
        CancellationToken ct
    )
    {
        if (!Guid.TryParse(request.Id, out var id))
            return Error.Validation("Invalid email ID.");

        var email = await _repo.GetByIdAsync(id, ct);
        if (email == null)
            return Error.NotFound("Sent email not found.");

        return email.MapToResponse();
    }
}

// ═══════════════════════════════════════════════════════════
// Shared Mapper
// ═══════════════════════════════════════════════════════════

internal static class SentEmailMapper
{
    public static SentEmailResponse MapToResponse(this SentEmailLog l) =>
        new(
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
            l.RecipientId?.ToString(),
            l.Cc,
            l.Bcc,
            l.RetryCount
        );
}
