using AstraFlow.Mediator;
using Communication.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Templates;

/// <summary>
/// Archives an owned message template using strict encrypted ID decryption and evicts cache.
/// </summary>
public sealed class ArchiveMessageTemplateCommandHandler
    : IRequestHandler<ArchiveMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<ArchiveMessageTemplateCommandHandler> _logger;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public ArchiveMessageTemplateCommandHandler(
        IMessageTemplateRepository templateRepository,
        ICommunicationUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<ArchiveMessageTemplateCommandHandler> logger,
        ICurrentUser currentUser,
        ITemplateRenderer? templateRenderer = null
    )
    {
        _templateRepository = templateRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
    }

    public async Task<Result> Handle(ArchiveMessageTemplateCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
        {
            return Result.Failure(Error.Validation("Invalid template ID."));
        }

        var template = await _templateRepository.GetByIdAsync(decryptedId.Value, ct);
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

        template.IsActive = false;
        template.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        _logger.LogInformation("Archived template '{Key}' (ID {Id})", template.Key, template.Id);

        return Result.Success();
    }
}
