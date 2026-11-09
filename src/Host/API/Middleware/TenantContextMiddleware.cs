using System.Net;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Identity.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// Validates tenant-context switching before the selected tenant becomes ambient scope.
/// </summary>
/// <remarks>
/// Tenant-scoped callers must target their own tenant or a descendant. A tenantless
/// protected platform administrator needs a live, target-bound audited Identity grant.
/// The validated tenant is placed in server-owned request items; downstream tenant
/// scoping never trusts the raw client header.
/// </remarks>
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
        ITenantHierarchyService tenantHierarchy,
        ITenantContextGrantVerifier tenantContextGrantVerifier
    )
    {
        context.Items.Remove(TenantContextRequestItemKeys.ValidatedTenantId);
        var tenantContextHeader = context.Request.Headers[TenantContextHeader].FirstOrDefault();

        if (string.IsNullOrEmpty(tenantContextHeader))
        {
            await _next(context);
            return;
        }

        if (!currentUser.HasPermission(DrillDownPermission))
        {
            _logger.LogWarning(
                "User {UserId} attempted tenant context switch to '{TenantContext}' without {Permission} permission",
                currentUser.Id,
                tenantContextHeader,
                DrillDownPermission
            );

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_FORBIDDEN",
                $"You do not have permission to switch tenant context. Missing permission: {DrillDownPermission}"
            );
            return;
        }

        var targetTenantId = idEncryption.TryDecrypt(tenantContextHeader);
        if (targetTenantId is null || targetTenantId == Guid.Empty)
        {
            _logger.LogWarning(
                "User {UserId} sent an undecryptable {Header} value",
                currentUser.Id,
                TenantContextHeader
            );

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_INVALID",
                "The tenant context supplied is not valid."
            );
            return;
        }

        var callerTenantId = currentUser.ClaimTenantId;
        var permitted = callerTenantId.HasValue
            ? await tenantHierarchy.IsDescendantOrSameAsync(
                callerTenantId.Value,
                targetTenantId.Value,
                context.RequestAborted
            )
            : currentUser.IsSystemProtectedAdmin
                && currentUser.Id.HasValue
                && await tenantContextGrantVerifier.HasActiveGrantAsync(
                    currentUser.Id.Value,
                    targetTenantId.Value,
                    context.RequestAborted
                );

        if (!permitted)
        {
            _logger.LogWarning(
                "SECURITY: User {UserId} with tenant {CallerTenantId} attempted unauthorized drill-down into tenant {TargetTenantId}",
                currentUser.Id,
                callerTenantId,
                targetTenantId
            );

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_OUT_OF_SCOPE",
                "You may only switch context to an authorized tenant."
            );
            return;
        }

        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId.Value;
        await _next(context);
    }

    private static async Task WriteForbiddenAsync(HttpContext context, string error, string message)
    {
        context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(
            new
            {
                error,
                message,
                code = 403,
            }
        );
    }
}

/// <summary>
/// Extension method for registering TenantContextMiddleware.
/// </summary>
public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContextValidation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantContextMiddleware>();
    }
}
