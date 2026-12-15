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
            Username = TruncateNullable(currentUser.Username, 100),
            IsAdmin = currentUser.IsAdmin,
            IpAddress = TruncateNullable(httpContextInfo?.IpAddress, 50),
            UserAgent = TruncateNullable(httpContextInfo?.UserAgent, 500),
            CorrelationId = TruncateNullable(httpContextInfo?.CorrelationId, 50),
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

    private static string? TruncateNullable(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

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
