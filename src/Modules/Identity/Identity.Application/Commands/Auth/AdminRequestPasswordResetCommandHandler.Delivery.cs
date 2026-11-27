using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

public sealed partial class AdminRequestPasswordResetCommandHandler
{
    private async Task<string> ResolveResetBaseUrlAsync(
        IReadOnlyList<Domain.Entities.Admin> eligibleAdmins,
        Guid? scopedTenantId,
        CancellationToken ct
    )
    {
        Domain.Entities.Admin? singleTenantAdmin = null;
        if (scopedTenantId.HasValue && scopedTenantId.Value != Guid.Empty)
        {
            singleTenantAdmin = eligibleAdmins.FirstOrDefault(a =>
                a.TenantId == scopedTenantId.Value
            );
        }
        else if (eligibleAdmins.Count == 1 && eligibleAdmins[0].TenantId.HasValue)
        {
            singleTenantAdmin = eligibleAdmins[0];
        }

        if (singleTenantAdmin?.TenantId is Guid tid && singleTenantAdmin.Tenant is not null)
        {
            return await _tenantUrlResolver.GetTenantUrlAsync(
                tid,
                singleTenantAdmin.Tenant.Code,
                "reset-password",
                ct
            );
        }

        return _tenantUrlResolver.GetPlatformUrl("reset-password");
    }

    private async Task SendTemplateSafelyAsync(
        string recipientEmail,
        string templateName,
        IDictionary<string, string> templateData,
        string kindLabel,
        CancellationToken ct
    )
    {
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(recipientEmail, templateName, templateData, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(
                ex,
                "Failed to send admin password reset {Kind} email",
                kindLabel
            );
        }
    }
}
