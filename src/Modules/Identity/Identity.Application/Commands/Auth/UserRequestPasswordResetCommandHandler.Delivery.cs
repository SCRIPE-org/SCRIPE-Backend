using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

public sealed partial class UserRequestPasswordResetCommandHandler
{
    private async Task<string> ResolveResetBaseUrlAsync(
        IReadOnlyList<Domain.Entities.User> eligibleUsers,
        Guid? scopedTenantId,
        CancellationToken ct
    )
    {
        Domain.Entities.User? singleTenantUser = null;
        if (scopedTenantId.HasValue && scopedTenantId.Value != Guid.Empty)
        {
            singleTenantUser = eligibleUsers.FirstOrDefault(a =>
                a.TenantId == scopedTenantId.Value
            );
        }
        else if (eligibleUsers.Count == 1 && eligibleUsers[0].TenantId.HasValue)
        {
            singleTenantUser = eligibleUsers[0];
        }

        if (singleTenantUser?.TenantId is Guid tid && singleTenantUser.Tenant is not null)
        {
            return await _tenantUrlResolver.GetTenantUrlAsync(
                tid,
                singleTenantUser.Tenant.Code,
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
            _logger.LogError(ex, "Failed to send user password reset {Kind} email", kindLabel);
        }
    }
}
