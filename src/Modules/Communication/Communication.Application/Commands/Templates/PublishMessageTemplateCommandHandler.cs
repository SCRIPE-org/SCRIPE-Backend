using AstraFlow.Mediator;
using Communication.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Templates;

/// <summary>
/// Represents the PublishMessageTemplateCommandHandler type.
/// </summary>
public sealed class PublishMessageTemplateCommandHandler
    : IRequestHandler<PublishMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly IMessageTemplateVersionRepository _versionRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<PublishMessageTemplateCommandHandler> _logger;
    private readonly ICurrentUser _currentUser;

    public PublishMessageTemplateCommandHandler(
        IMessageTemplateRepository templateRepository,
        IMessageTemplateVersionRepository versionRepository,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<PublishMessageTemplateCommandHandler> logger,
        ICurrentUser currentUser
    )
    {
        _templateRepository = templateRepository;
        _versionRepository = versionRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(PublishMessageTemplateCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var templateId))
        {
            return Result.Failure(Error.Validation("Invalid template ID format."));
        }

        var template = await _templateRepository.GetByIdAsync(templateId, ct);
        if (template == null)
        {
            return Result.Failure(Error.NotFound("Template not found."));
        }

        // Ownership guard: see UpdateMessageTemplateCommandHandler (Core.Application) — a
        // tenant-scoped caller must never publish a new version of a shared global template or
        // another tenant's override.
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

        // Get latest version number
        var latestVersion = await _versionRepository.GetLatestVersionAsync(templateId, ct);
        var newVersionNumber = (latestVersion?.VersionNumber ?? 0) + 1;

        // Create immutable version snapshot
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

        _logger.LogInformation(
            "Published template '{Key}' version {Version}",
            template.Key,
            newVersionNumber
        );

        return Result.Success();
    }
}
