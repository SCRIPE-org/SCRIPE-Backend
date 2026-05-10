using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Queries;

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
