using System.Security.Claims;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Security;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Live JWT principal, tenant, and plugin-token status validation executed after signature
/// verification succeeds.
/// </summary>
public static partial class DependencyInjection
{
    /// <summary>
    /// Validates live account and tenant status for authenticated bearer tokens on each request.
    /// Plugin-scoped tokens (<c>plugin_token=true</c> / <c>scope=plugin-api</c>) authenticate a
    /// plugin installation rather than an entry in <c>CustomerAccounts</c> or <c>Users</c>, so they are
    /// verified against the active, unsuspended target <c>Tenant</c>.
    /// </summary>
    /// <param name="context">The JWT bearer token validation context.</param>
    internal static async Task ValidateAccountStatusAsync(TokenValidatedContext context)
    {
        try
        {
            var idClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (
                string.IsNullOrEmpty(idClaim)
                || !Guid.TryParse(idClaim, out var id)
                || id == Guid.Empty
            )
            {
                context.Fail("Invalid token: missing or invalid ID claim");
                return;
            }

            using var scope = context.HttpContext.RequestServices.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var ct = context.HttpContext.RequestAborted;
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.PreAuthLookup,
                "JwtTokenValidation.ValidateAccountStatus"
            );

            if (PluginTokenValidationGuard.IsPluginToken(context.Principal))
            {
                await ValidatePluginTokenTenantStatusAsync(context, dbContext, ct);
                return;
            }

            if (!AccountPrincipalClaims.TryRead(context.Principal, out var isOperationalUser))
            {
                context.Fail("Invalid or missing account principal type");
                return;
            }

            if (isOperationalUser)
            {
                if (context.Principal?.HasClaim(c => c.Type == "tenant_id") == true)
                {
                    context.Fail("Invalid operational tenant claim");
                    return;
                }

                var userTenantClaims = context.Principal?.FindAll("tenantId").ToArray() ?? [];
                Guid? userClaimTenantId = null;
                if (userTenantClaims.Length > 1)
                {
                    context.Fail("Duplicate operational tenant claim");
                    return;
                }
                if (userTenantClaims.Length == 1)
                {
                    if (
                        !Guid.TryParse(userTenantClaims[0].Value, out var parsedTenantId)
                        || parsedTenantId == Guid.Empty
                    )
                    {
                        context.Fail("Invalid operational tenant claim");
                        return;
                    }
                    userClaimTenantId = parsedTenantId;
                }

                var userActive = await IsPrincipalActiveAsync(
                    dbContext,
                    id,
                    isOperationalUser: true,
                    userClaimTenantId,
                    ct
                );

                if (!userActive)
                {
                    context.Fail(
                        "User no longer exists, is inactive, or belongs to an inactive tenant"
                    );
                }

                return;
            }

            // A token issued before a tenant reassignment must not follow the account.
            if (
                context.Principal?.FindAll("tenantId").ToArray() is not [var tenantClaim]
                || !Guid.TryParse(tenantClaim.Value, out var customerTenantId)
                || customerTenantId == Guid.Empty
                || context.Principal.HasClaim(c => c.Type == "tenant_id")
            )
            {
                context.Fail("Invalid customer tenant");
                return;
            }

            var customerAccountActive = await IsPrincipalActiveAsync(
                dbContext,
                id,
                isOperationalUser: false,
                customerTenantId,
                ct
            );

            if (!customerAccountActive)
            {
                context.Fail(
                    "Customer account no longer exists, is inactive, or belongs to an inactive tenant"
                );
            }
        }
        catch (OperationCanceledException)
        {
            context.Fail("Request cancelled");
        }
    }

    /// <summary>
    /// Verifies that the referenced operational user or customer account and its owning tenant
    /// (when applicable) remain active, non-deleted, and non-suspended.
    /// Shared by symmetric JWT validation and downstream OpenIddict access-token validation.
    /// </summary>
    internal static async Task<bool> IsPrincipalActiveAsync(
        IdentityDbContext dbContext,
        Guid id,
        bool isOperationalUser,
        Guid? claimTenantId,
        CancellationToken ct
    )
    {
        if (isOperationalUser)
        {
            var userActive = await dbContext
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.Id == id && a.TenantId == claimTenantId && !a.IsDeleted)
                .Select(a =>
                    (bool?)(
                        a.IsActive
                        && (
                            a.TenantId == null
                            || (
                                a.Tenant != null
                                && a.Tenant.IsActive
                                && !a.Tenant.IsSuspended
                                && !a.Tenant.IsDeleted
                            )
                        )
                    )
                )
                .FirstOrDefaultAsync(ct);

            return userActive == true;
        }

        if (!claimTenantId.HasValue || claimTenantId.Value == Guid.Empty)
            return false;

        var customerAccountActive = await dbContext
            .CustomerAccounts.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Id == id && u.TenantId == claimTenantId.Value && !u.IsDeleted)
            .Select(u =>
                (bool?)(
                    u.IsActive
                    && u.Tenant != null
                    && u.Tenant.IsActive
                    && !u.Tenant.IsSuspended
                    && !u.Tenant.IsDeleted
                )
            )
            .FirstOrDefaultAsync(ct);

        return customerAccountActive == true;
    }

    private static async Task ValidatePluginTokenTenantStatusAsync(
        TokenValidatedContext context,
        IdentityDbContext dbContext,
        CancellationToken ct
    )
    {
        if (
            !PluginTokenValidationGuard.IsRequestAllowed(
                context.Principal,
                context.HttpContext.Request.Path,
                out var pluginRejectionReason
            )
        )
        {
            context.Fail(pluginRejectionReason);
            return;
        }

        var primaryTenantClaim = context.Principal?.FindFirst("tenantId")?.Value;
        var secondaryTenantClaim = context.Principal?.FindFirst("tenant_id")?.Value;
        if (
            primaryTenantClaim is not null
            && secondaryTenantClaim is not null
            && !string.Equals(
                primaryTenantClaim,
                secondaryTenantClaim,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            context.Fail("Plugin token contains conflicting tenant claims");
            return;
        }

        var tenantClaim = primaryTenantClaim ?? secondaryTenantClaim;
        if (!Guid.TryParse(tenantClaim, out var tenantId) || tenantId == Guid.Empty)
        {
            context.Fail("Plugin token is missing a valid tenant claim");
            return;
        }

        var tenantActive = await dbContext
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(t => t.Id == tenantId && t.IsActive && !t.IsSuspended && !t.IsDeleted, ct);

        if (!tenantActive)
        {
            context.Fail("Plugin token tenant does not exist or is inactive");
        }
    }
}
