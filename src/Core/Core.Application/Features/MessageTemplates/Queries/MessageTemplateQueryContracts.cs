using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Queries;

// ═══════════════════════════════════════════════════════════
// DTOs
// ═══════════════════════════════════════════════════════════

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

// ═══════════════════════════════════════════════════════════
// Queries
// ═══════════════════════════════════════════════════════════

public sealed record GetMessageTemplatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Channel = null,
    string? Category = null,
    string? Language = null,
    bool? IsActive = null
) : IQuery<PagedResult<MessageTemplateResponse>>;

public sealed record GetMessageTemplateByIdQuery(string Id) : IQuery<MessageTemplateResponse>;
