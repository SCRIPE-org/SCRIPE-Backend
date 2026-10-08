using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Application.Features.Email.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the SentEmailResponse type.
/// </summary>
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
    int RetryCount,
    string? Attachments
);

/// <summary>
/// Represents the RecipientSearchResult type.
/// </summary>
public sealed record RecipientSearchResult(string Id, string Username, string? Email, string Type);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Queries
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
) : IQuery<Result<PagedResult<SentEmailResponse>>>;

/// <summary>
/// Get a single sent email by ID
/// </summary>
public sealed record GetSentEmailByIdQuery(string Id) : IQuery<Result<SentEmailResponse>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Shared Mapper
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

internal static class SentEmailMapper
{
    public static SentEmailResponse MapToResponse(
        this SentEmailLog l,
        IIdEncryptionService idEncryption
    ) =>
        new(
            idEncryption.Encrypt(l.Id),
            l.To,
            l.Subject,
            l.Body,
            l.Status.ToString(),
            l.CreatedAt,
            l.SentAt,
            l.ScheduledAt,
            l.ErrorMessage,
            idEncryption.Encrypt(l.SentByAdminId),
            l.TemplateKey,
            l.RecipientType.ToString(),
            l.RecipientId.HasValue ? idEncryption.Encrypt(l.RecipientId.Value) : null,
            l.Cc,
            l.Bcc,
            l.RetryCount,
            l.Attachments
        );
}
