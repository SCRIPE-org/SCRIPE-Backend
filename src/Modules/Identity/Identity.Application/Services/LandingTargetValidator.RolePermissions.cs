using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Platform-only PBAC, context-scope compatibility, and syntax-fallback checks for
/// <see cref="LandingTargetValidator"/>.
/// </summary>
public sealed partial class LandingTargetValidator
{
    private static readonly IReadOnlySet<string> EmptyPermissions = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    );

    private static bool RequiresPlatformOnlyPermission(
        string? resource,
        HashSet<string>? permissionSet,
        IReadOnlySet<string> platformOnlyPermissions
    )
    {
        if (string.IsNullOrWhiteSpace(resource) || platformOnlyPermissions.Count == 0)
            return false;

        var alternatives = resource.Split(
            '|',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        if (alternatives.Length == 0)
            return false;

        var heldPermissions = permissionSet ?? EmptyPermissions;
        var nonPlatformPerms = heldPermissions
            .Where(p => !platformOnlyPermissions.Contains(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var anyPlatformAlternative = false;
        var anyNonPlatformAlternativeSatisfied = false;

        foreach (var alt in alternatives)
        {
            var tokens = alt.Split(
                ['&', '+'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            var altRequiresPlatform = false;

            foreach (var token in tokens)
            {
                if (token.Contains('.', StringComparison.Ordinal))
                {
                    if (platformOnlyPermissions.Contains(token))
                    {
                        altRequiresPlatform = true;
                        break;
                    }
                }
                else
                {
                    var prefix = token + ".";
                    var matchingHeld = heldPermissions
                        .Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (
                        matchingHeld.Count > 0
                        && matchingHeld.All(platformOnlyPermissions.Contains)
                    )
                    {
                        altRequiresPlatform = true;
                        break;
                    }

                    var viewCode = $"{token}.view";
                    var readCode = $"{token}.read";
                    var viewPlatform = platformOnlyPermissions.Contains(viewCode);
                    var readPlatform = platformOnlyPermissions.Contains(readCode);
                    if (
                        (viewPlatform && (!heldPermissions.Contains(readCode) || readPlatform))
                        || (readPlatform && (!heldPermissions.Contains(viewCode) || viewPlatform))
                    )
                    {
                        altRequiresPlatform = true;
                        break;
                    }
                }
            }

            if (altRequiresPlatform)
            {
                anyPlatformAlternative = true;
            }
            else if (
                permissionSet is null
                || MenuPermissionEvaluator.HasResourceViewPermission(alt, nonPlatformPerms)
            )
            {
                anyNonPlatformAlternativeSatisfied = true;
            }
        }

        return anyPlatformAlternative && !anyNonPlatformAlternativeSatisfied;
    }

    private static bool IsWorkspaceScopeCompatible(Workspace workspace, Guid? roleTenantId)
    {
        if (roleTenantId.HasValue)
            return workspace.ContextScope != WorkspaceContextScope.PlatformOnly;

        return workspace.ContextScope != WorkspaceContextScope.TenantOnly
            && workspace.Type != WorkspaceType.Module;
    }

    private static bool IsMenuItemScopeCompatible(MenuItem item, Guid? roleTenantId) =>
        roleTenantId.HasValue ? !item.RequiresPlatformContext : !item.RequiresTenantContext;

    private static bool IsTenantAllowedByScopeJson(string? tenantScopeJson, Guid? roleTenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantScopeJson))
            return true;

        try
        {
            var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(tenantScopeJson);
            if (scopedTenants is not { Count: > 0 })
                return true;

            return roleTenantId.HasValue && scopedTenants.Contains(roleTenantId.Value);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Fallback validation when optional <see cref="LandingTargetValidator"/> is omitted in unit tests.
    /// Rejects workspace/menu tokens fail-closed when repository backing is unavailable.
    /// </summary>
    internal static Result<string?> ValidateSyntaxAndEnforcementOnly(
        string? rawTarget,
        bool isLandingEnforced,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(rawTarget))
        {
            return isLandingEnforced
                ? Error.Validation(
                    ErrorCodes.InvalidLandingTarget,
                    ResolveText(
                        l,
                        "role.landingEnforcedRequiresTarget",
                        "Enforced landing requires a specific overview, workspace, or menu target."
                    )
                )
                : Result.Success<string?>(null);
        }

        if (!LandingTargetParser.TryParse(rawTarget, out var parsed))
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.invalidLandingTarget",
                    "Invalid or inaccessible startup landing target."
                )
            );
        }

        if (isLandingEnforced && parsed.Kind is LandingTargetKind.Default or LandingTargetKind.Hub)
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.landingEnforcedRequiresTarget",
                    "Enforced landing requires a specific overview, workspace, or menu target."
                )
            );
        }

        if (parsed.Kind is LandingTargetKind.Workspace or LandingTargetKind.MenuItem)
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                ResolveText(
                    l,
                    "role.invalidLandingTarget",
                    "Invalid or inaccessible startup landing target."
                )
            );
        }

        return Result.Success<string?>(parsed.NormalizedToken);
    }
}
