using Core.Application.Abstractions;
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
    private readonly IIdEncryptionService _idEncryption;

    public GetMessageTemplatesQueryHandler(
        IMessageTemplateRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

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
                _idEncryption.Encrypt(t.Id),
                t.Key,
                t.Channel.ToString(),
                t.Subject,
                t.Body,
                t.Language,
                t.IsActive,
                t.TenantId.HasValue ? _idEncryption.Encrypt(t.TenantId.Value) : null,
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
    private readonly IIdEncryptionService _idEncryption;

    public GetMessageTemplateByIdQueryHandler(
        IMessageTemplateRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<MessageTemplateResponse>> Handle(
        GetMessageTemplateByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(decryptedId.Value, ct);
        if (template == null)
            return Error.NotFound("Template not found.");

        return new MessageTemplateResponse(
            _idEncryption.Encrypt(template.Id),
            template.Key,
            template.Channel.ToString(),
            template.Subject,
            template.Body,
            template.Language,
            template.IsActive,
            template.TenantId.HasValue ? _idEncryption.Encrypt(template.TenantId.Value) : null,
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
