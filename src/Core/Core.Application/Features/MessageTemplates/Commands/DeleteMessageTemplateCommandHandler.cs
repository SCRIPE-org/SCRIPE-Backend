using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Soft-deletes a message template on <c>CommunicationDbContext</c> and evicts template cache.
/// </summary>
public sealed class DeleteMessageTemplateCommandHandler
    : IRequestHandler<DeleteMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public DeleteMessageTemplateCommandHandler(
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
        DeleteMessageTemplateCommand request,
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

        await _repo.DeleteAsync(template, cancellationToken);
        await _repo.SaveChangesAsync(cancellationToken);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        return Result.Success();
    }
}
