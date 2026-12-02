using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Queries;

/// <summary>
/// Represents the GetMessageTemplateByIdQueryHandler type.
/// </summary>
public sealed class GetMessageTemplateByIdQueryHandler
    : IRequestHandler<GetMessageTemplateByIdQuery, Result<MessageTemplateResponse>>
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
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(decryptedId.Value, cancellationToken);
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
