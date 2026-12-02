using AstraFlow.Mediator;
using Communication.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Templates;

/// <summary>
/// Publishes an immutable version snapshot of an owned message template using strict encrypted ID decryption.
/// </summary>
public sealed class PublishMessageTemplateCommandHandler
    : IRequestHandler<PublishMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly IMessageTemplateVersionRepository _versionRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<PublishMessageTemplateCommandHandler> _logger;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public PublishMessageTemplateCommandHandler(
        IMessageTemplateRepository templateRepository,
        IMessageTemplateVersionRepository versionRepository,
        ICommunicationUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<PublishMessageTemplateCommandHandler> logger,
        ICurrentUser currentUser,
        ITemplateRenderer? templateRenderer = null
    )
    {
        _templateRepository = templateRepository;
        _versionRepository = versionRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
    }

    public async Task<Result> Handle(PublishMessageTemplateCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
        {
            return Result.Failure(Error.Validation("Invalid template ID."));
        }
        var templateId = decryptedId.Value;

        var template = await _templateRepository.GetByIdAsync(templateId, ct);
        if (template == null)
        {
            return Result.Failure(Error.NotFound("Template not found."));
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (template.TenantId != _currentUser.TenantId)
            {
                return Result.Failure(Error.NotFound("Template not found."));
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Result.Failure(Error.NotFound("Template not found."));
        }

        var latestVersion = await _versionRepository.GetLatestVersionAsync(templateId, ct);
        var newVersionNumber = (latestVersion?.VersionNumber ?? 0) + 1;

        var version = new MessageTemplateVersion
        {
            Id = Guid.NewGuid(),
            TemplateId = templateId,
            VersionNumber = newVersionNumber,
            Subject = template.Subject,
            BodyHtml = template.Body,
            BodyText = template.Body,
            PublishedAt = DateTime.UtcNow,
            IsImmutable = true,
            CreatedAt = DateTime.UtcNow,
        };

        template.Version = newVersionNumber;
        template.ModifiedAt = DateTime.UtcNow;

        await _versionRepository.AddAsync(version, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        _logger.LogInformation(
            "Published template '{Key}' version {Version}",
            template.Key,
            newVersionNumber
        );

        return Result.Success();
    }
}
