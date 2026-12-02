using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Services;

/// <summary>
/// Centralizes enforcement of tenant-level <see cref="TenantAuthenticationMode"/> (<c>Hybrid</c> vs
/// <c>SsoOnly</c>) and audited owner break-glass local login across password login, workspace
/// discovery, password recovery, and local password-rotation handlers.
/// </summary>
public static class TenantSsoPolicyHelper
{
    /// <summary>
    /// Error code returned when a tenant enforces <see cref="TenantAuthenticationMode.SsoOnly"/> and
    /// local password authentication or recovery is disallowed.
    /// </summary>
    public const string SsoRequiredErrorCode = "Identity.SsoRequired";

    /// <summary>
    /// Resolves effective <see cref="TenantSettings"/> for a tenant, preferring the already-loaded
    /// entity graph before querying <see cref="ISecurityPolicyService"/> or <see cref="ITenantRepository"/>.
    /// </summary>
    public static async Task<TenantSettings?> ResolveEffectiveSettingsAsync(
        TenantEntity? loadedTenant,
        Guid? tenantId,
        ISecurityPolicyService? securityPolicyService,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return null;

        if (loadedTenant?.Settings is not null)
            return loadedTenant.Settings;

        if (securityPolicyService is not null)
            return await securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId.Value, ct);

        if (tenantRepository is not null)
        {
            var tenant = await tenantRepository.GetByIdWithSettingsReadOnlyAsync(
                tenantId.Value,
                ct
            );
            return tenant?.Settings;
        }

        return null;
    }

    /// <summary>
    /// Returns true if the administrator qualifies as a break-glass tenant owner/primary emergency operator.
    /// </summary>
    public static bool IsEligibleBreakGlassOwner(AdminEntity admin) =>
        admin.IsProtected || admin.IsLastSuperAdminInTenant || admin.IsSuperAdmin;

    /// <summary>
    /// Evaluates whether local password login is allowed for <paramref name="admin"/> under
    /// <see cref="TenantAuthenticationMode"/>. Break-glass usage is audited by the caller AFTER
    /// credential verification succeeds; denied break-glass attempts are audited immediately.
    /// </summary>
    public static async Task<(Error? Error, bool UsedBreakGlass)> EvaluateAdminLoginAsync(
        AdminEntity admin,
        bool breakGlassRequested,
        ISecurityPolicyService? securityPolicyService,
        ITenantRepository? tenantRepository,
        IAuditService? auditService,
        CancellationToken ct
    )
    {
        if (!admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty)
            return (null, false);

        var settings = await ResolveEffectiveSettingsAsync(
            admin.Tenant,
            admin.TenantId,
            securityPolicyService,
            tenantRepository,
            ct
        );

        if (settings?.AuthenticationMode != TenantAuthenticationMode.SsoOnly)
            return (null, false);

        if (
            breakGlassRequested
            && settings.AllowOwnerBreakGlassLocalLogin
            && IsEligibleBreakGlassOwner(admin)
        )
        {
            return (null, true);
        }

        if (breakGlassRequested && auditService is not null)
        {
            await auditService.LogSecurityEventAsync(
                AuditEventTypes.BreakGlassLocalLoginDenied,
                JsonSerializer.Serialize(
                    new
                    {
                        AdminId = admin.Id,
                        TenantId = admin.TenantId,
                        AllowOwnerBreakGlassLocalLogin = settings.AllowOwnerBreakGlassLocalLogin,
                        IsEligibleOwner = IsEligibleBreakGlassOwner(admin),
                    }
                ),
                ct
            );
        }

        return (
            Error.Forbidden(
                SsoRequiredErrorCode,
                "Single Sign-On (SSO) is required for this workspace. Local password login is disabled."
            ),
            false
        );
    }

    /// <summary>
    /// Returns true when the specified tenant enforces <see cref="TenantAuthenticationMode.SsoOnly"/>,
    /// meaning local password recovery and local password changes are disabled for standard workflows.
    /// </summary>
    public static async Task<bool> IsSsoOnlyTenantAsync(
        TenantEntity? loadedTenant,
        Guid? tenantId,
        ISecurityPolicyService? securityPolicyService,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        var settings = await ResolveEffectiveSettingsAsync(
            loadedTenant,
            tenantId,
            securityPolicyService,
            tenantRepository,
            ct
        );
        return settings?.AuthenticationMode == TenantAuthenticationMode.SsoOnly;
    }
}
