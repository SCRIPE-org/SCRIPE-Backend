using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Application.Features.MessageTemplates.Commands;
using Communication.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Application.Commands.Templates;

public sealed class ArchiveMessageTemplateCommandHandler : IRequestHandler<ArchiveMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<ArchiveMessageTemplateCommandHandler> _logger;

    public ArchiveMessageTemplateCommandHandler(
        IMessageTemplateRepository templateRepository,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<ArchiveMessageTemplateCommandHandler> logger)
    {
        _templateRepository = templateRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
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

        template.IsActive = false;
        template.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("Archived template '{Key}' (ID {Id})", template.Key, template.Id);

        return Result.Success();
    }
}
