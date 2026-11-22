using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> emitting OpenTelemetry
/// metrics and structured logs for per-workspace entry start-page resolution.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    internal void RecordWorkspaceEntryTelemetry(
        Guid? adminId,
        string contextKey,
        WorkspaceEntryResolutionResult resolved,
        bool isImpersonating
    )
    {
        var contextType = string.Equals(
            contextKey,
            AdminWorkspaceEntryPreference.PlatformContextKey,
            StringComparison.OrdinalIgnoreCase
        )
            ? "platform"
            : "tenant";
        var sourceTier = resolved.EffectiveHomeSource ?? "None";

        WorkspaceEntryResolutionsCounter.Add(
            1,
            new KeyValuePair<string, object?>("source_tier", sourceTier),
            new KeyValuePair<string, object?>("workspace_key", resolved.WorkspaceKey),
            new KeyValuePair<string, object?>("context_type", contextType)
        );

        if (resolved.WasFallbackApplied)
        {
            var reason = resolved.FallbackReason ?? "target_unavailable";
            WorkspaceEntryFallbacksCounter.Add(
                1,
                new KeyValuePair<string, object?>("fallback_reason", reason),
                new KeyValuePair<string, object?>("workspace_key", resolved.WorkspaceKey)
            );
            _logger.LogWarning(
                "Workspace entry fallback Admin={AdminId} Context={ContextKey} Workspace={WorkspaceKey} AttemptedTarget={AttemptedTarget} ResolvedRoute={ResolvedRoute} SourceTier={SourceTier} WinningRoleCode={WinningRoleCode} FallbackReason={FallbackReason} IsImpersonating={IsImpersonating}",
                adminId,
                contextKey,
                resolved.WorkspaceKey,
                resolved.AttemptedTarget,
                resolved.EffectiveHomeRoute,
                sourceTier,
                resolved.WinningRoleCode,
                reason,
                isImpersonating
            );
            return;
        }

        if (sourceTier is "RoleEnforced" or "PersonalOverride" or "RoleDefault")
        {
            _logger.LogInformation(
                "Workspace entry resolved Admin={AdminId} Context={ContextKey} Workspace={WorkspaceKey} AttemptedTarget={AttemptedTarget} ResolvedRoute={ResolvedRoute} SourceTier={SourceTier} WinningRoleCode={WinningRoleCode} FallbackReason={FallbackReason} IsImpersonating={IsImpersonating}",
                adminId,
                contextKey,
                resolved.WorkspaceKey,
                resolved.AttemptedTarget,
                resolved.EffectiveHomeRoute,
                sourceTier,
                resolved.WinningRoleCode,
                resolved.FallbackReason,
                isImpersonating
            );
        }
    }
}
