using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;

namespace Identity.Application.Services;

internal static partial class RolePermissionAssignmentValidator
{
    private static Result<string?> ResolveValidatedRecordScope(
        string? recordScope,
        string permissionCode,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        string? effectiveRecordScope = null;
        if (!string.IsNullOrWhiteSpace(recordScope))
        {
            var trimmedRecordScope = recordScope.Trim().ToLowerInvariant();
            if (!RecordScopeNames.ValidCanonicalValues.Contains(trimmedRecordScope))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Unsupported record scope '{recordScope}' for permission '{permissionCode}'."
                );
            }

            effectiveRecordScope = trimmedRecordScope;
        }

        if (!currentUser.IsSystemProtectedAdmin && !currentUser.IsSuperAdmin)
        {
            if (
                currentUser.PermissionRecordScopes.TryGetValue(
                    permissionCode,
                    out var callerRecordScopeRaw
                )
                && RecordScopeNames.TryParse(callerRecordScopeRaw, out var callerRecordScope)
                && callerRecordScope != RecordScopeKind.None
            )
            {
                if (effectiveRecordScope is null)
                {
                    effectiveRecordScope = RecordScopeNames.ToCanonicalString(callerRecordScope);
                }
                else if (
                    RecordScopeNames.TryParse(effectiveRecordScope, out var requestedRecordScope)
                    && !BoundGrantEvaluator.ScopeDominates(callerRecordScope, requestedRecordScope)
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        localizer["role.permissionEscalation", new { permission = permissionCode }]
                    );
                }
            }
            else if (effectiveRecordScope is null)
            {
                effectiveRecordScope = RecordScopeNames.Own;
            }
            else if (
                !string.Equals(
                    effectiveRecordScope,
                    RecordScopeNames.Own,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    localizer["role.permissionEscalation", new { permission = permissionCode }]
                );
            }
        }

        return Result.Success(effectiveRecordScope);
    }
}
