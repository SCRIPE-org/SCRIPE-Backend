using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Represents the UpdateMessageTemplateCommandHandler type.
/// </summary>
public sealed class UpdateMessageTemplateCommandHandler
    : IRequestHandler<UpdateMessageTemplateCommand, Result>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public UpdateMessageTemplateCommandHandler(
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
        UpdateMessageTemplateCommand request,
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

        // Ownership guard: a tenant-scoped caller must never mutate a shared global template
        // (TenantId == null) or another tenant's override — only a platform-level caller (no
        // TenantId) may manage global definitions. Treated as NotFound rather than Forbidden to
        // avoid leaking existence of another tenant's row (matches CustomFields' Update/Delete
        // guard shape). The null-TenantId branch requires IsSuperAdmin — a null-tenant caller with
        // no platform grant is not "trusted", matching this session's other ownership-guard fixes.
        if (_currentUser.TenantId.HasValue)
        {
            if (template.TenantId != _currentUser.TenantId)
                return Error.NotFound("Template not found.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound("Template not found.");
        }

        // Validate Scriban syntax before saving
        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            var parsed = Template.Parse(request.Body);
            if (parsed.HasErrors)
            {
                var errors = string.Join("; ", parsed.Messages.Select(m => m.Message));
                return Error.Validation($"Template body has syntax errors: {errors}");
            }
        }

        template.Subject = request.Subject;
        template.Body = request.Body;
        template.IsActive = request.IsActive;
        template.Description = request.Description;
        template.PlaceholderSchema = request.PlaceholderSchema;
        template.DesignVariables = request.DesignVariables;
        template.Category = request.Category;
        template.Tags = request.Tags;
        template.Version += 1;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
