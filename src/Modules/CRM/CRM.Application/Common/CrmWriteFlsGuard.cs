using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;

namespace CRM.Application.Common;

/// <summary>
/// Shared in-handler write-path field-level security (FLS) guard ensuring direct handler
/// invocations obey the same restricted-field and custom-field rules as
/// <see cref="FieldRestrictionEnforcementBehavior{TRequest, TResponse}"/>.
/// </summary>
internal static class CrmWriteFlsGuard
{
    /// <summary>
    /// Validates <paramref name="command"/> against the caller's restricted fields for
    /// <see cref="IHasRestrictableFields.RestrictableResource"/>, returning a
    /// <see cref="ErrorCodes.FieldRestricted"/> error naming only the resource if violated.
    /// </summary>
    internal static async Task<Error?> EnsureAllowedAsync(
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        ICurrentUser currentUser,
        IHasRestrictableFields command,
        CancellationToken ct
    )
    {
        if (restrictedFieldsResolver is null || currentUser.IsSystemProtectedAdmin)
            return null;

        var restrictedFields = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            command.RestrictableResource,
            ct
        );
        if (restrictedFields is null || restrictedFields.Count == 0)
            return null;

        if (FieldRestrictionWriteValidator.HasRestrictedWriteViolation(command, restrictedFields))
        {
            return Error.Forbidden(
                ErrorCodes.FieldRestricted,
                $"Write access denied for restricted fields on {command.RestrictableResource}."
            );
        }

        return null;
    }

    /// <summary>
    /// Validates an explicit set of resource field names against the caller's restricted fields
    /// when a command triggers a secondary cross-resource write (e.g., lead-to-opportunity conversion).
    /// </summary>
    internal static async Task<Error?> EnsureSuppliedFieldsAllowedAsync(
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        ICurrentUser currentUser,
        string resource,
        CancellationToken ct,
        params (string FieldName, bool IsSupplied)[] fields
    )
    {
        if (restrictedFieldsResolver is null || currentUser.IsSystemProtectedAdmin)
            return null;

        var anySupplied = false;
        foreach (var (_, isSupplied) in fields)
        {
            if (isSupplied)
            {
                anySupplied = true;
                break;
            }
        }

        if (!anySupplied)
            return null;

        var restrictedFields = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            resource,
            ct
        );
        if (restrictedFields is null || restrictedFields.Count == 0)
            return null;

        foreach (var (fieldName, isSupplied) in fields)
        {
            if (isSupplied && restrictedFields.Contains(fieldName))
            {
                return Error.Forbidden(
                    ErrorCodes.FieldRestricted,
                    $"Write access denied for restricted fields on {resource}."
                );
            }
        }

        return null;
    }
}
