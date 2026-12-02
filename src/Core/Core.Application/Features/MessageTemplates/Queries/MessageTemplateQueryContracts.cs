using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the MessageTemplateResponse type.
/// </summary>
public sealed record MessageTemplateResponse(
    string Id,
    string Key,
    string Channel,
    string? Subject,
    string Body,
    string Language,
    bool IsActive,
    string? TenantId,
    string? Description,
    string? PlaceholderSchema,
    string? DesignVariables,
    int Version,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Category,
    string? Tags,
    int UsageCount,
    DateTime? LastUsedAt
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Queries
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetMessageTemplatesQuery type.
/// </summary>
public sealed record GetMessageTemplatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Channel = null,
    string? Category = null,
    string? Language = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<MessageTemplateResponse>>>;

/// <summary>
/// Represents the GetMessageTemplateByIdQuery type.
/// </summary>
public sealed record GetMessageTemplateByIdQuery(string Id)
    : IQuery<Result<MessageTemplateResponse>>;
