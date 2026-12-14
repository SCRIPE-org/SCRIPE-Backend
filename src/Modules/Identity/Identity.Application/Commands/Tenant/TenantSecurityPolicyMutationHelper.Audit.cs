using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

internal static partial class TenantSecurityPolicyMutationHelper
{
    private static AuditLog BuildSecurityPolicyAuditLog(
        Guid tenantId,
        TenantSettings settings,
        SecurityPolicyPatch patch,
        ICurrentUser currentUser,
        IHttpContextInfo? httpContextInfo
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            EventType = "Tenant.SecurityPolicyUpdated",
            EntityType = nameof(TenantSettings),
            EntityId = settings.Id.ToString(),
            TenantId = tenantId,
            UserId = currentUser.Id,
            Username = currentUser.Username,
            IsAdmin = currentUser.IsAdmin,
            IpAddress = httpContextInfo?.IpAddress,
            UserAgent = httpContextInfo?.UserAgent,
            CorrelationId = httpContextInfo?.CorrelationId,
            ModuleTag = "Identity",
            IsSuccess = true,
            Metadata = JsonSerializer.Serialize(
                new
                {
                    TargetTenantId = tenantId,
                    ActorId = currentUser.Id,
                    ActorEffectiveTenantId = currentUser.EffectiveTenantId,
                    patch.Require2FA,
                    patch.PasswordMinLength,
                    patch.PasswordExpiryDays,
                    patch.LoginLockoutThreshold,
                    patch.IdentityProviderMode,
                    AuthenticationMode = patch.AuthenticationMode?.ToString(),
                    patch.AllowOwnerBreakGlassLocalLogin,
                    VenueOperatorScopeMode = patch.VenueOperatorScopeMode?.ToString(),
                }
            ),
            Timestamp = DateTime.UtcNow,
        };

    private static async Task TryDeliverImmediateSecurityAuditAsync(
        IAuditService? auditService,
        AuditLog securityAuditLog,
        bool hasDurableOutbox,
        CancellationToken ct
    )
    {
        if (auditService == null)
        {
            return;
        }

        try
        {
            await auditService.WriteCommittedEntityChangeAsync(securityAuditLog, ct);
        }
        catch (NotSupportedException)
        {
            await auditService.WriteLogAsync(securityAuditLog, ct);
        }
        catch when (hasDurableOutbox)
        {
            // Committed OutboxMessage guarantees durable idempotent delivery under securityAuditLog.Id.
        }
    }
}
