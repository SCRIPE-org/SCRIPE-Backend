using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Handlers
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the CreateMessageTemplateCommandHandler type.
/// </summary>
public sealed class CreateMessageTemplateCommandHandler
    : IRequestHandler<CreateMessageTemplateCommand, Result<string>>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;

    public CreateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!Enum.TryParse<MessageChannel>(request.Channel, true, out var channel))
            return Error.Validation("Invalid channel. Must be 'Email', 'SMS', or 'Push'.");

        // Tenant scoping is derived server-side from the caller's own session, never from a
        // client-supplied value — a tenant-scoped admin can only ever create a template owned by
        // their own tenant; only a platform-level caller (no TenantId) can create a global
        // (TenantId = null) template. Previously this command trusted a raw client-supplied
        // `TenantId` string with zero ownership check, letting any caller stamp an arbitrary
        // tenant's GUID (or null/global) onto a new template.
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

        var existing = await _repo.GetByKeyAsync(
            request.Key,
            request.Language,
            tenantId,
            cancellationToken
        );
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
