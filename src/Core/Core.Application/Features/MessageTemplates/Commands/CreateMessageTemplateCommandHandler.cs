using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Creates a message template on <c>CommunicationDbContext</c> and evicts template cache.
/// </summary>
public sealed class CreateMessageTemplateCommandHandler
    : IRequestHandler<CreateMessageTemplateCommand, Result<string>>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public CreateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        ITemplateRenderer? templateRenderer = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
    }

    public async Task<Result<string>> Handle(
        CreateMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.TryParse<MessageChannel>(request.Channel, true, out var channel))
            return Error.Validation("Invalid channel. Must be 'Email', 'SMS', or 'Push'.");

        var tenantId = _currentUser.TenantId;

        if (tenantId.HasValue)
        {
            var maxTemplates = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Communication.EmailTemplates.MaxPerTenant",
                cancellationToken
            );
            if (maxTemplates >= 0)
            {
                var (_, currentCount) = await _repo.GetAllAsync(
                    1,
                    1,
                    tenantId: tenantId,
                    ct: cancellationToken
                );
                if (currentCount >= maxTemplates)
                {
                    return Error.Validation(
                        $"Maximum message templates limit reached ({maxTemplates})."
                    );
                }
            }
        }

        // Allow a tenant admin to create a tenant-specific override even when a global
        // (TenantId == null) template already exists with the same Key + Language.
        var existing = await _repo.GetByKeyAsync(
            request.Key,
            request.Language,
            tenantId,
            cancellationToken
        );
        if (existing != null && existing.TenantId == tenantId)
        {
            return Error.Validation(
                $"A template with key '{request.Key}' already exists for language '{request.Language}'."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            var parsed = Template.Parse(request.Body);
            if (parsed.HasErrors)
            {
                var errors = string.Join("; ", parsed.Messages.Select(m => m.Message));
                return Error.Validation($"Template body has syntax errors: {errors}");
            }
        }

        var body =
            channel == MessageChannel.Email && !string.IsNullOrWhiteSpace(request.Body)
                ? MessageTemplateBodySanitizer.SanitizeEmailTemplateBody(request.Body)
                : request.Body;

        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = request.Key,
            Channel = channel,
            Subject = request.Subject,
            Body = body,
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
        await _repo.SaveChangesAsync(cancellationToken);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        return _idEncryption.Encrypt(template.Id);
    }
}
