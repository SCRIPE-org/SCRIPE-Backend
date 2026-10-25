using System.Net;
using Core.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// Validates tenant-context switching (drill-down) on every request carrying the
/// <c>X-Tenant-Context</c> header.
/// </summary>
/// <remarks>
/// <para>
/// Two things must be true before a drill-down is honoured, and they are
/// genuinely different questions:
/// </para>
/// <list type="number">
///   <item><description><b>May this user drill down at all?</b> — the
///   <c>tenants.drill_down</c> permission.</description></item>
///   <item><description><b>May this user drill down <i>into that</i> tenant?</b> —
///   the target must be the caller's own tenant or a descendant of it.</description></item>
/// </list>
/// <para>
/// Only the first was ever checked. Because <c>CurrentUserService.ContextTenantId</c>
/// feeds <c>TenantId</c>, which feeds the global EF query filter, passing an
/// arbitrary tenant id here granted full read <i>and write</i> access to that
/// tenant. The permission's own description says "switch context to a CHILD
/// tenant" — this now enforces it.
/// </para>
/// <para>
/// Failures return 403 and are logged as security events: an out-of-hierarchy
/// drill-down attempt is not a mistake a normal client makes.
/// </para>
/// </remarks>
/// <summary>
/// Represents the TenantContextMiddleware type.
/// </summary>
public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantContextMiddleware> _logger;

    private const string TenantContextHeader = "X-Tenant-Context";
    private const string DrillDownPermission = "tenants.drill_down";

    public TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ITenantHierarchyService tenantHierarchy)
    {
        var tenantContextHeader = context.Request.Headers[TenantContextHeader].FirstOrDefault();

        if (string.IsNullOrEmpty(tenantContextHeader))
        {
            await _next(context);
            return;
        }

        // ── 1. May this user drill down at all? ──
        if (!currentUser.HasPermission(DrillDownPermission))
        {
            _logger.LogWarning(
                "User {UserId} attempted tenant context switch to '{TenantContext}' without {Permission} permission",
                currentUser.Id,
                tenantContextHeader,
                DrillDownPermission);

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_FORBIDDEN",
                $"You do not have permission to switch tenant context. Missing permission: {DrillDownPermission}");
            return;
        }

        // ── 2. May this user drill down INTO THIS tenant? ──
        // A platform admin whose own ClaimTenantId is null has no hierarchy to be
        // constrained by; the system-protected admin is the deliberate break-glass
        // account. Everyone else must stay inside their own subtree.
        var callerTenantId = currentUser.ClaimTenantId;
        if (!currentUser.IsSystemProtectedAdmin)
        {
            if (!callerTenantId.HasValue)
            {
                _logger.LogWarning(
                    "SECURITY: Tenantless non-protected user {UserId} attempted drill-down into {TenantContext}",
                    currentUser.Id,
                    tenantContextHeader);

                await WriteForbiddenAsync(
                    context,
                    "TENANT_CONTEXT_FORBIDDEN",
                    "Tenantless accounts cannot switch tenant context.");
                return;
            }

            var targetTenantId = idEncryption.TryDecrypt(tenantContextHeader);
            if (targetTenantId is null || targetTenantId == Guid.Empty)
            {
                _logger.LogWarning(
                    "User {UserId} sent an undecryptable {Header} value",
                    currentUser.Id,
                    TenantContextHeader);

                await WriteForbiddenAsync(
                    context,
                    "TENANT_CONTEXT_INVALID",
                    "The tenant context supplied is not valid.");
                return;
            }

            var permitted = await tenantHierarchy.IsDescendantOrSameAsync(
                callerTenantId.Value,
                targetTenantId.Value,
                context.RequestAborted);

            if (!permitted)
            {
                // Security event: the caller holds drill-down but aimed it at a
                // tenant outside their subtree.
                _logger.LogWarning(
                    "SECURITY: User {UserId} of tenant {CallerTenantId} attempted drill-down into non-descendant tenant {TargetTenantId}",
                    currentUser.Id,
                    callerTenantId.Value,
                    targetTenantId);

                await WriteForbiddenAsync(
                    context,
                    "TENANT_CONTEXT_OUT_OF_SCOPE",
                    "You may only switch context to your own tenant or one beneath it.");
                return;
            }
        }

        await _next(context);
    }

    private static async Task WriteForbiddenAsync(HttpContext context, string error, string message)
    {
        context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error, message, code = 403 });
    }
}

/// <summary>
/// Extension method for registering TenantContextMiddleware
/// </summary>
public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContextValidation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantContextMiddleware>();
    }
}
