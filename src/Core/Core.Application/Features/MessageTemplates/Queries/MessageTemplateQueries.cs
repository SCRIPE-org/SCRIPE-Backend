using Core.Application.Common;
using Core.Application.Messaging;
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

// ═══════════════════════════════════════════════════════════
// Handlers
// ═══════════════════════════════════════════════════════════

public sealed class GetMessageTemplatesQueryHandler
    : IQueryHandler<GetMessageTemplatesQuery, PagedResult<MessageTemplateResponse>>
{
    private readonly IMessageTemplateRepository _repo;

    public GetMessageTemplatesQueryHandler(IMessageTemplateRepository repo) => _repo = repo;

    public async Task<Result<PagedResult<MessageTemplateResponse>>> Handle(
        GetMessageTemplatesQuery request,
        CancellationToken ct
    )
    {
        var (items, total) = await _repo.GetAllAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.Channel,
            request.Category,
            request.Language,
            request.IsActive,
            ct
        );

        var responses = items
            .Select(t => new MessageTemplateResponse(
                t.Id.ToString(),
                t.Key,
                t.Channel.ToString(),
                t.Subject,
                t.Body,
                t.Language,
                t.IsActive,
                t.TenantId?.ToString(),
                t.Description,
                t.PlaceholderSchema,
                t.DesignVariables,
                t.Version,
                t.CreatedAt,
                t.ModifiedAt,
                t.Category,
                t.Tags,
                t.UsageCount,
                t.LastUsedAt
            ))
            .ToList();

        return new PagedResult<MessageTemplateResponse>(
            responses,
            total,
            request.Page,
            request.PageSize
        );
    }
}

public sealed class GetMessageTemplateByIdQueryHandler
    : IQueryHandler<GetMessageTemplateByIdQuery, MessageTemplateResponse>
{
    private readonly IMessageTemplateRepository _repo;

    public GetMessageTemplateByIdQueryHandler(IMessageTemplateRepository repo) => _repo = repo;

    public async Task<Result<MessageTemplateResponse>> Handle(
        GetMessageTemplateByIdQuery request,
        CancellationToken ct
    )
    {
        if (!Guid.TryParse(request.Id, out var id))
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(id, ct);
        if (template == null)
            return Error.NotFound("Template not found.");

        return new MessageTemplateResponse(
            template.Id.ToString(),
            template.Key,
            template.Channel.ToString(),
            template.Subject,
            template.Body,
            template.Language,
            template.IsActive,
            template.TenantId?.ToString(),
            template.Description,
            template.PlaceholderSchema,
            template.DesignVariables,
            template.Version,
            template.CreatedAt,
            template.ModifiedAt,
            template.Category,
            template.Tags,
            template.UsageCount,
            template.LastUsedAt
        );
    }
}
