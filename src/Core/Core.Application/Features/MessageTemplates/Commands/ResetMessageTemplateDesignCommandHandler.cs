using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Resets a message template's design tokens on <c>CommunicationDbContext</c> with EN/AR parity.
/// </summary>
public sealed class ResetMessageTemplateDesignCommandHandler
    : IRequestHandler<ResetMessageTemplateDesignCommand, Result>
{
    private const string PlatformDefaultDesignVariablesEn =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} SCRIPE. All rights reserved.""}";

    private const string PlatformDefaultDesignVariablesAr =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} سكرايب. جميع الحقوق محفوظة.""}";

    private readonly IMessageTemplateRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITemplateRenderer? _templateRenderer;

    public ResetMessageTemplateDesignCommandHandler(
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
        ResetMessageTemplateDesignCommand request,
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

        template.DesignVariables = string.Equals(
            template.Language,
            "ar",
            StringComparison.OrdinalIgnoreCase
        )
            ? PlatformDefaultDesignVariablesAr
            : PlatformDefaultDesignVariablesEn;
        template.Version += 1;

        await _repo.SaveChangesAsync(cancellationToken);
        _templateRenderer?.InvalidateCache(template.Key, template.Language, template.TenantId);

        return Result.Success();
    }
}
