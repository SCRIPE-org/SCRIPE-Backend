using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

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

    private static async Task<TenantSettings> ResolveOrInitializeLocalSettingsAsync(
        Guid tenantId,
        Domain.Entities.Tenant tenant,
        ITenantRepository? tenantRepository,
        IRlsElevationScope? rlsElevation,
        CancellationToken ct
    )
    {
        TenantSettings? inherited = null;
        if (tenantRepository is not null && tenant.ParentTenantId.HasValue)
        {
            var visited = new HashSet<Guid> { tenantId };
            var nextParentId = tenant.ParentTenantId;
            using var rlsScope = rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "TenantSecurityPolicyMutationHelper.ResolveInheritedSettings"
            );

            for (var depth = 0; depth < 10 && nextParentId.HasValue; depth++)
            {
                if (!visited.Add(nextParentId.Value))
                {
                    break;
                }

                var ancestor = await tenantRepository.GetByIdWithSettingsReadOnlyAsync(
                    nextParentId.Value,
                    ct
                );
                if (ancestor is null)
                {
                    break;
                }

                if (ancestor.Settings is not null)
                {
                    inherited = ancestor.Settings;
                    break;
                }

                nextParentId = ancestor.ParentTenantId;
            }
        }

        if (inherited is null)
        {
            return new TenantSettings { TenantId = tenantId };
        }

        return new TenantSettings
        {
            TenantId = tenantId,
            VenueOperatorScopeMode = inherited.VenueOperatorScopeMode,
            MaxAdmins = inherited.MaxAdmins,
            MaxRoles = inherited.MaxRoles,
            MaxSubTenants = inherited.MaxSubTenants,
            PasswordMinLength = inherited.PasswordMinLength,
            PasswordRequireUppercase = inherited.PasswordRequireUppercase,
            PasswordRequireLowercase = inherited.PasswordRequireLowercase,
            PasswordRequireNumber = inherited.PasswordRequireNumber,
            PasswordRequireSpecial = inherited.PasswordRequireSpecial,
            PasswordHistoryCount = inherited.PasswordHistoryCount,
            CheckBreachedPasswords = inherited.CheckBreachedPasswords,
            PasswordExpiryDays = inherited.PasswordExpiryDays,
            LoginLockoutThreshold = inherited.LoginLockoutThreshold,
            LoginLockoutMinutes = inherited.LoginLockoutMinutes,
            Require2FA = inherited.Require2FA,
            AuditRetentionDays = inherited.AuditRetentionDays,
            AuditEnabled = inherited.AuditEnabled,
            LogoUrl = inherited.LogoUrl,
            PrimaryColor = inherited.PrimaryColor,
            CompanyName = inherited.CompanyName,
            SecondaryColor = inherited.SecondaryColor,
            FaviconUrl = inherited.FaviconUrl,
            LoginHeadline = inherited.LoginHeadline,
            LoginSubtitle = inherited.LoginSubtitle,
            IdentityProviderMode = inherited.IdentityProviderMode,
            AuthenticationMode = inherited.AuthenticationMode,
            AllowOwnerBreakGlassLocalLogin = inherited.AllowOwnerBreakGlassLocalLogin,
            LoginBrandingJson = inherited.LoginBrandingJson,
            DashboardThemeJson = inherited.DashboardThemeJson,
            AllowedLayoutsJson = inherited.AllowedLayoutsJson,
            AllowAdminThemeOverride = inherited.AllowAdminThemeOverride,
            AllowedAdminSettingsJson = inherited.AllowedAdminSettingsJson,
            LoginTextOverridesJson = inherited.LoginTextOverridesJson,
            CustomFeaturesJson = inherited.CustomFeaturesJson,
            SlotConfigJson = inherited.SlotConfigJson,
            AuthPagesBrandingJson = inherited.AuthPagesBrandingJson,
        };
    }
}
