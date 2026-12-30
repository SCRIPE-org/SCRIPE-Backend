using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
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
            IsOperationalUser = currentUser.IsOperationalUser,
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

    internal static async Task TryDeliverImmediateSecurityAuditAsync(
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

    internal static async Task<Error?> SaveChangesOrUniqueConflictAsync(
        IIdentityUnitOfWork unitOfWork,
        bool createdLocalSettings,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        var conflictMsg = localizer["entity.concurrencyConflict"];
        var resolvedMsg =
            string.IsNullOrWhiteSpace(conflictMsg) || conflictMsg == "entity.concurrencyConflict"
                ? "Security policy settings were modified by another operation. Please refresh and retry."
                : conflictMsg;

        try
        {
            return await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
                unitOfWork,
                resolvedMsg,
                ct
            );
        }
        catch (Exception ex)
            when (createdLocalSettings && IsDuplicateTenantSettingsInsertConflict(ex))
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, $"CONFLICT: {resolvedMsg}");
        }
    }

    private static bool IsDuplicateTenantSettingsInsertConflict(Exception exception)
    {
        if (exception.GetType().Name != "DbUpdateException")
        {
            return false;
        }

        for (Exception? cur = exception; cur is not null; cur = cur.InnerException)
        {
            var type = cur.GetType();
            var sqlState = type.GetProperty("SqlState")?.GetValue(cur) as string;
            var numberObj = type.GetProperty("Number")?.GetValue(cur);
            var sqliteCodeObj = type.GetProperty("SqliteErrorCode")?.GetValue(cur);
            var constraintName = type.GetProperty("ConstraintName")?.GetValue(cur) as string;
            var msg = cur.Message ?? string.Empty;

            var isUniqueViolation =
                string.Equals(sqlState, "23505", StringComparison.Ordinal)
                || numberObj is 2601 or 2627
                || (
                    sqliteCodeObj is 19
                    && msg.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
                )
                || msg.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase);

            if (!isUniqueViolation)
            {
                continue;
            }

            if (
                (
                    !string.IsNullOrEmpty(constraintName)
                    && (
                        constraintName.Contains(
                            "tenant_settings",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || constraintName.Contains(
                            "TenantSettings",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                )
                || msg.Contains("IX_tenant_settings_tenant_id", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("tenant_settings", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("TenantSettings", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    internal static async Task<TenantSettings> ResolveOrInitializeLocalSettingsAsync(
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
            MaxUsers = inherited.MaxUsers,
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
            IsSafeMode = inherited.IsSafeMode,
            AuditRetentionDays = inherited.AuditRetentionDays,
            AuditEnabled = inherited.AuditEnabled,
            LogoUrl = inherited.LogoUrl,
            PrimaryColor = inherited.PrimaryColor,
            CompanyName = inherited.CompanyName,
            SecondaryColor = inherited.SecondaryColor,
            FaviconUrl = inherited.FaviconUrl,
            LoginHeadline = inherited.LoginHeadline,
            LoginSubtitle = inherited.LoginSubtitle,
            TermsOfServiceUrl = inherited.TermsOfServiceUrl,
            PrivacyPolicyUrl = inherited.PrivacyPolicyUrl,
            IdentityProviderMode = inherited.IdentityProviderMode,
            AuthenticationMode = inherited.AuthenticationMode,
            AllowOwnerBreakGlassLocalLogin = inherited.AllowOwnerBreakGlassLocalLogin,
            LoginBrandingJson = inherited.LoginBrandingJson,
            DashboardThemeJson = inherited.DashboardThemeJson,
            DefaultThemeMode = inherited.DefaultThemeMode,
            DefaultLanguage = inherited.DefaultLanguage,
            DefaultSidebarCollapsed = inherited.DefaultSidebarCollapsed,
            AllowedLayoutsJson = inherited.AllowedLayoutsJson,
            AllowUserThemeOverride = inherited.AllowUserThemeOverride,
            AllowUserPreferenceOverride = inherited.AllowUserPreferenceOverride,
            AllowedUserSettingsJson = inherited.AllowedUserSettingsJson,
            AllowedUserPreferencePathsJson = inherited.AllowedUserPreferencePathsJson,
            LoginTextOverridesJson = inherited.LoginTextOverridesJson,
            CustomFeaturesJson = inherited.CustomFeaturesJson,
            SlotConfigJson = inherited.SlotConfigJson,
            AuthPagesBrandingJson = inherited.AuthPagesBrandingJson,
            OverviewLayoutJson = inherited.OverviewLayoutJson,
        };
    }
}
