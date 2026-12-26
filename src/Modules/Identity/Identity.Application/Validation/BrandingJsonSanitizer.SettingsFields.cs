using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;

namespace Identity.Application.Validation;

/// <summary>
/// Aggregate tenant customization field validation helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Validates and sanitizes an optional JSON object payload, invoking <paramref name="assign"/>
    /// with normalized canonical JSON when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyObjectJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeObjectJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional JSON array payload (including arrays of objects),
    /// invoking <paramref name="assign"/> when valid or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyArrayJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeArrayJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional <c>AllowedAdminSettingsJson</c> allowlist payload (array or <c>allowedPaths</c> object).
    /// </summary>
    public static Error? ValidateAndApplyAllowedAdminSettingsJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeAllowedAdminSettingsJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Validates and sanitizes an optional JSON string-array allowlist payload, invoking
    /// <paramref name="assign"/> with normalized JSON when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyStringArrayJson(
        string? input,
        string fieldName,
        int maxLength,
        Action<string?> assign
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = ValidateAndSanitizeStringArrayJson(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }

    /// <summary>
    /// Strictly validates and sanitizes a dashboard theme JSON payload, invoking
    /// <paramref name="assign"/> when valid, or returning a validation <see cref="Error"/>.
    /// </summary>
    public static Error? ValidateAndApplyThemeJson(
        string? input,
        string fieldName,
        Action<string?> assign,
        int maxLength = 20000
    )
    {
        if (input == null)
        {
            return null;
        }

        var res = DashboardThemeJsonValidator.TryValidateStrict(input, fieldName, maxLength);
        if (!res.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                res.ErrorMessage ?? $"Invalid {fieldName} payload."
            );
        }

        assign(res.SanitizedJson);
        return null;
    }
}
