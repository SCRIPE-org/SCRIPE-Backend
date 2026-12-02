using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Post-commit verification email, default onboarding, and audit logging helpers for <see cref="CreateTenantCommandHandler"/>.
/// </summary>
public sealed partial class CreateTenantCommandHandler
{
    private async Task<Result<CreateTenantResult>> ExecutePostCommitStepsAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Guid? resolvedParentId,
        Identity.Domain.Entities.Admin superAdminUser,
        string adminUsername,
        string rawToken,
        CancellationToken ct
    )
    {
        if (resolvedParentId.HasValue)
        {
            await _quotaService.OnResourceCreatedAsync(resolvedParentId.Value, "subtenant", ct);
        }

        await _quotaService.OnResourceCreatedAsync(tenant.Id, "admin", ct);
        await _quotaService.OnResourceCreatedAsync(tenant.Id, "role", ct);
        await _quotaService.OnResourceCreatedAsync(tenant.Id, "role", ct); // SuperAdmin + Default roles.

        await TryProvisionTenantKeyAsync(tenant, ct);
        await TrySaveAdminCustomFieldsAsync(request, tenant, superAdminUser, ct);

        var encryptedTenantId = _idEncryption.Encrypt(tenant.Id);
        var subscriptionResult = await TryAssignEditionAsync(request, encryptedTenantId, ct);
        if (subscriptionResult.IsFailure)
        {
            return subscriptionResult.Error;
        }

        var setupPath = $"setup-account?token={Uri.EscapeDataString(rawToken)}";
        var accountSetupUrl = await _urlResolver.GetTenantUrlAsync(
            tenant.Id,
            tenant.Code,
            setupPath,
            ct
        );

        await TryQueueAccountSetupEmailAsync(request, tenant, adminUsername, accountSetupUrl, ct);
        await TryLogCreationAuditAsync(tenant, adminUsername, ct);

        return new CreateTenantResult(
            TenantId: encryptedTenantId,
            AdminId: _idEncryption.Encrypt(superAdminUser.Id),
            AdminUsername: adminUsername,
            AdminEmail: request.AdminEmail.Trim().ToLowerInvariant(),
            AccountSetupUrl: accountSetupUrl,
            SubscriptionId: subscriptionResult.Value,
            EditionAssignmentError: null
        );
    }

    private async Task TryProvisionTenantKeyAsync(
        Identity.Domain.Entities.Tenant tenant,
        CancellationToken ct
    )
    {
        if (_cryptoProvisioner == null)
        {
            return;
        }

        try
        {
            var provResult = await _cryptoProvisioner.ProvisionTenantKeyAsync(
                tenant.Id,
                tenant.Code,
                ct
            );
            if (provResult.IsFailure)
            {
                _logger.LogWarning(
                    "Auto-provisioning cryptographic key for tenant {TenantId} failed: {Error}",
                    tenant.Id,
                    provResult.Error.Message
                );
            }
        }
        catch (Exception provEx)
        {
            _logger.LogWarning(
                provEx,
                "Unexpected error during cryptographic key auto-provisioning for tenant {TenantId}",
                tenant.Id
            );
        }
    }

    private async Task TrySaveAdminCustomFieldsAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        Identity.Domain.Entities.Admin superAdminUser,
        CancellationToken ct
    )
    {
        if (_customFieldService == null || request.AdminCustomFieldValues is not { Count: > 0 })
        {
            return;
        }

        try
        {
            var cfResult = await _customFieldService.SaveFieldsFromSetupAsync(
                "identity.admin",
                superAdminUser.Id,
                tenant.Id,
                request.AdminCustomFieldValues,
                ct
            );
            if (cfResult.IsFailure)
            {
                _logger.LogWarning(
                    "Failed to save administrator custom fields during tenant creation for admin {AdminId}: {Error}",
                    superAdminUser.Id,
                    cfResult.Error.Message
                );
            }
        }
        catch (Exception cfEx)
        {
            _logger.LogError(
                cfEx,
                "Unexpected error saving administrator custom fields during tenant creation for admin {AdminId}",
                superAdminUser.Id
            );
        }
    }

    private async Task<Result<string?>> TryAssignEditionAsync(
        CreateTenantCommand request,
        string encryptedTenantId,
        CancellationToken ct
    )
    {
        if (
            !request.AssignEditionOnCreate
            || string.IsNullOrWhiteSpace(request.EditionId)
            || _subscriptionManager is null
        )
        {
            return (string?)null;
        }

        var assignResult = await _subscriptionManager.AssignEditionAsync(
            tenantId: encryptedTenantId,
            editionId: request.EditionId,
            subscriptionType: request.SubscriptionType,
            endDate: null,
            currency: string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency,
            skipPayment: request.SkipPayment,
            negotiatedAmount: request.NegotiatedAmount,
            negotiatedCurrency: request.NegotiatedCurrency,
            ct: ct,
            promoCode: request.PromoCode,
            promotionId: request.PromotionId
        );

        if (assignResult.IsSuccess)
        {
            return assignResult.Value;
        }

        _logger.LogWarning(
            "Edition assignment failed for Tenant {TenantId}: {Error} — rolling back tenant creation",
            encryptedTenantId,
            assignResult.Error.Message
        );

        if (_mediator is not null)
        {
            await _mediator.Send(new RollbackTenantCreationCommand(encryptedTenantId), ct);
        }

        return assignResult.Error;
    }

    private async Task TryQueueAccountSetupEmailAsync(
        CreateTenantCommand request,
        Identity.Domain.Entities.Tenant tenant,
        string adminUsername,
        string accountSetupUrl,
        CancellationToken ct
    )
    {
        try
        {
            await _emailQueue.QueueEmailAsync(
                new EmailMessage(
                    To: request.AdminEmail.Trim().ToLowerInvariant(),
                    Subject: "Set up your SCRIPE admin account",
                    Body: string.Empty,
                    TemplateName: "AccountSetup",
                    TemplateData: new Dictionary<string, string>
                    {
                        { "TenantName", tenant.Name },
                        { "Username", adminUsername },
                        { "SetupUrl", accountSetupUrl },
                        { "ExpiryHours", "24" },
                    },
                    SenderRole: EmailSenderRole.Support
                ),
                ct
            );

            _logger.LogInformation("Queued account setup email for tenant {TenantId}", tenant.Id);
        }
        catch (Exception emailEx)
        {
            _logger.LogError(
                emailEx,
                "Failed to queue account setup email for tenant {TenantId}. Admin can trigger a resend from the tenant details page.",
                tenant.Id
            );
        }
    }

    private async Task TryLogCreationAuditAsync(
        Identity.Domain.Entities.Tenant tenant,
        string adminUsername,
        CancellationToken ct
    )
    {
        try
        {
            await _auditService.LogSecurityEventAsync(
                "tenant.admin_created",
                $"Tenant '{tenant.Name}' ({tenant.Code}) created by admin {_currentUser.Id}. AdminUser: {adminUsername}.",
                ct
            );
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Failed to write tenant creation audit event for tenant {TenantId}",
                tenant.Id
            );
        }
    }
}
