using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Updates a message template on <c>CommunicationDbContext</c> and evicts template cache.
/// </summary>
public sealed class UpdateMessageTemplateCommandHandler
    : IRequestHandler<UpdateMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public UpdateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITemplateRenderer? templateRenderer = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _templateRenderer = templateRenderer;
    }

    public async Task<Result> Handle(
        UpdateMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(decryptedId.Value, cancellationToken);
        if (template == null)
            return Error.NotFound("Template not found.");

        if (_currentUser.TenantId.HasValue)
        {
            if (template.TenantId != _currentUser.TenantId)
                return Error.NotFound("Template not found.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound("Template not found.");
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
            template.Channel == MessageChannel.Email && !string.IsNullOrWhiteSpace(request.Body)
                ? MessageTemplateBodySanitizer.SanitizeEmailTemplateBody(request.Body)
                : request.Body;

        template.Subject = request.Subject;
        template.Body = body;
        template.IsActive = request.IsActive;
        template.Description = request.Description;
        template.PlaceholderSchema = request.PlaceholderSchema;
        template.DesignVariables = request.DesignVariables;
        template.Category = request.Category;
        template.Tags = request.Tags;
        template.Version += 1;

        await _repo.SaveChangesAsync(cancellationToken);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        return Result.Success();
    }
}
