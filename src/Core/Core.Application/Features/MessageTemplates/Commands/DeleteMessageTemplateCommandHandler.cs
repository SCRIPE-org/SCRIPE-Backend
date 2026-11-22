using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Represents the DeleteMessageTemplateCommandHandler type.
/// </summary>
public sealed class DeleteMessageTemplateCommandHandler
    : IRequestHandler<DeleteMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public DeleteMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(
        DeleteMessageTemplateCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null)
            return Error.Validation("Invalid template ID.");
        var id = decryptedId.Value;

        var template = await _repo.GetByIdAsync(id, cancellationToken);
        if (template == null)
            return Error.NotFound("Template not found.");

        // Ownership guard: see UpdateMessageTemplateCommandHandler — a tenant-scoped caller must
        // never delete a shared global template or another tenant's override. The null-TenantId
        // branch requires IsSuperAdmin, same reasoning as that handler.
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
