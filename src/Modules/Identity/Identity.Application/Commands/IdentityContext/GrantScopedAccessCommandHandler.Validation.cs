using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.IdentityContext;

public sealed partial class GrantScopedAccessCommandHandler
{
    private Result<string?> ResolveValidatedRecordScope(
        string? rawRecordScope,
        Permission permission,
        bool isProtected
    )
    {
        if (string.IsNullOrWhiteSpace(rawRecordScope))
        {
            return Result.Success<string?>(null);
        }

        var trimmedRecordScope = rawRecordScope.Trim().ToLowerInvariant();
        if (!RecordScopeNames.ValidCanonicalValues.Contains(trimmedRecordScope))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Unsupported record scope '{rawRecordScope}'."
            );
        }

        if (!isProtected && !_currentUser.IsSuperAdmin)
        {
            if (
                !_currentUser.PermissionRecordScopes.TryGetValue(
                    $"{permission.Resource}.{permission.Action}",
                    out var callerRecordScopeRaw
                ) || !RecordScopeNames.TryParse(callerRecordScopeRaw, out var callerRecordScope)
            )
            {
                if (
                    !string.Equals(
                        trimmedRecordScope,
                        RecordScopeNames.Own,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return AccountScopePolicyHelper.Forbidden(
                        _l,
                        ErrorCodes.PermissionEscalation,
                        "auth.forbidden"
                    );
                }
            }
            else if (
                !RecordScopeNames.TryParse(trimmedRecordScope, out var requestedRecordScope)
                || !BoundGrantEvaluator.ScopeDominates(callerRecordScope, requestedRecordScope)
            )
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.PermissionEscalation,
                    "auth.forbidden"
                );
            }
        }

        return Result.Success<string?>(trimmedRecordScope);
    }
}
