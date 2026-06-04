using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;


// ═══════════════════════════════════════════════════════════
// Handlers
// ═══════════════════════════════════════════════════════════

public sealed class CreateMessageTemplateCommandHandler
    : IRequestHandler<CreateMessageTemplateCommand, Result<string>>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.TryParse<MessageChannel>(request.Channel, true, out var channel))
            return Error.Validation("Invalid channel. Must be 'Email', 'SMS', or 'Push'.");

        // Validate unique key (key + language + tenantId)
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId) && Guid.TryParse(request.TenantId, out var tid))
            tenantId = tid;

        var existing = await _repo.GetByKeyAsync(request.Key, request.Language, tenantId, cancellationToken);
        if (existing != null)
            return Error.Validation(
                $"A template with key '{request.Key}' already exists for language '{request.Language}'."
            );

        // Validate Scriban syntax
        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            var parsed = Template.Parse(request.Body);
            if (parsed.HasErrors)
            {
                var errors = string.Join("; ", parsed.Messages.Select(m => m.Message));
                return Error.Validation($"Template body has syntax errors: {errors}");
            }
        }

        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = request.Key,
            Channel = channel,
            Subject = request.Subject,
            Body = request.Body,
            Language = request.Language,
            IsActive = request.IsActive,
            TenantId = tenantId,
            Description = request.Description,
            PlaceholderSchema = request.PlaceholderSchema,
            DesignVariables = request.DesignVariables,
            Version = 1,
            Category = request.Category,
            Tags = request.Tags,
        };

        await _repo.AddAsync(template, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return _idEncryption.Encrypt(template.Id);
    }
}
