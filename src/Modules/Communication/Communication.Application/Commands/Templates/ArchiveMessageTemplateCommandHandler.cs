using AstraFlow.Mediator;
using Communication.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Templates;

/// <summary>
/// Represents the ArchiveMessageTemplateCommandHandler type.
/// </summary>
public sealed class ArchiveMessageTemplateCommandHandler
    : IRequestHandler<ArchiveMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<ArchiveMessageTemplateCommandHandler> _logger;
    private readonly ICurrentUser _currentUser;

    public ArchiveMessageTemplateCommandHandler(
        IMessageTemplateRepository templateRepository,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<ArchiveMessageTemplateCommandHandler> logger,
        ICurrentUser currentUser
    )
    {
        _templateRepository = templateRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(ArchiveMessageTemplateCommand request, CancellationToken ct)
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
        // tenant-scoped caller must never archive a shared global template or another tenant's
        // override.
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

        template.IsActive = false;
        template.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("Archived template '{Key}' (ID {Id})", template.Key, template.Id);

        return Result.Success();
    }
}
