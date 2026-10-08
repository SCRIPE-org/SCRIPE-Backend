using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Represents the ResetMessageTemplateDesignCommandHandler type.
/// </summary>
public sealed class ResetMessageTemplateDesignCommandHandler
    : IRequestHandler<ResetMessageTemplateDesignCommand, Result>
{
    // Mirrors MessageTemplateSeeder's DesignVarsEn/DesignVarsAr constants exactly. Duplicated
    // rather than shared: Core.Application cannot depend on the Communication module (Core is
    // the shared kernel every module depends on, never the reverse â€” see AGENTS.md Â§6), and the
    // seeder's constants are private to that class regardless. If the platform palette changes,
    // update both.
    private const string PlatformDefaultDesignVariables =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""Â© {{CurrentYear}} SCRIPE. All rights reserved.""}";

    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public ResetMessageTemplateDesignCommandHandler(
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
        ResetMessageTemplateDesignCommand request,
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

        // Same ownership guard as UpdateMessageTemplateCommandHandler: a tenant-scoped caller
        // must never mutate a shared global template or another tenant's row. Treated as
        // NotFound, not Forbidden, to avoid leaking existence of another tenant's template. The
        // null-TenantId branch requires IsSuperAdmin, same reasoning as that handler.
        if (_currentUser.TenantId.HasValue)
        {
            if (template.TenantId != _currentUser.TenantId)
                return Error.NotFound("Template not found.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound("Template not found.");
        }

        template.DesignVariables = PlatformDefaultDesignVariables;
        template.Version += 1;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
