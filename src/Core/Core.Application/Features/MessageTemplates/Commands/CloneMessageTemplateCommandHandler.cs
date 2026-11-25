using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Clones an accessible message template into the caller's scope on <c>CommunicationDbContext</c>.
/// </summary>
public sealed class CloneMessageTemplateCommandHandler
    : IRequestHandler<CloneMessageTemplateCommand, Result<string>>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ITemplateRenderer? _templateRenderer;

    public CloneMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        ITemplateRenderer? templateRenderer = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _templateRenderer = templateRenderer;
    }

    public async Task<Result<string>> Handle(
        CloneMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");

        // Null-tenant non-SuperAdmin callers cannot mint global (TenantId == null) templates.
        var targetTenantId = _currentUser.TenantId;
        if (!targetTenantId.HasValue && !_currentUser.IsSuperAdmin)
            return Error.NotFound("Source template not found.");

        var source = await _repo.GetByIdAsync(decryptedId.Value, cancellationToken);
        if (source == null)
            return Error.NotFound("Source template not found.");

        // Tenant-scoped callers may clone only global templates or their own tenant's templates.
        if (
            targetTenantId.HasValue
            && source.TenantId.HasValue
            && source.TenantId != targetTenantId
        )
        {
            return Error.NotFound("Source template not found.");
        }

        if (targetTenantId.HasValue && _featureChecker is not null)
        {
            var maxTemplates = await _featureChecker.GetLimitAsync(
                targetTenantId.Value,
                "Communication.EmailTemplates.MaxPerTenant",
                cancellationToken
            );
            if (maxTemplates >= 0)
            {
                var (_, currentCount) = await _repo.GetAllAsync(
                    1,
                    1,
                    tenantId: targetTenantId,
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

        var suffix = string.IsNullOrWhiteSpace(request.NewKeySuffix)
            ? "_copy"
            : $"_{request.NewKeySuffix.Trim()}";
        var cloneKey = $"{source.Key}{suffix}";

        var existing = await _repo.GetByKeyAsync(
            cloneKey,
            source.Language,
            targetTenantId,
            cancellationToken
        );
        if (existing != null && existing.TenantId == targetTenantId)
        {
            return Error.Validation(
                $"A template with key '{cloneKey}' already exists for language '{source.Language}'."
            );
        }

        var clone = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = cloneKey,
            Channel = source.Channel,
            Subject = source.Subject,
            Body = source.Body,
            Language = source.Language,
            IsActive = false, // Clones start inactive
            TenantId = targetTenantId,
            Description = $"Clone of {source.Key}: {source.Description}",
            PlaceholderSchema = source.PlaceholderSchema,
            DesignVariables = source.DesignVariables,
            Version = 1,
            Category = source.Category,
            Tags = source.Tags,
        };

        await _repo.AddAsync(clone, cancellationToken);
        await _repo.SaveChangesAsync(cancellationToken);
        _templateRenderer?.InvalidateCache(clone.Key, clone.Language, clone.TenantId);

        return _idEncryption.Encrypt(clone.Id);
    }
}
