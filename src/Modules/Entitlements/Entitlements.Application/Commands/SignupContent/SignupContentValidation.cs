using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent;

internal static class SignupContentValidation
{
    private static readonly string[] AllowedRelativePrefixes =
    [
        "/seed/",
        "/assets/",
        "/images/",
        "/uploads/",
    ];

    public static Result<string> RequiredText(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return Error.Validation($"{field}_required", $"{field} is required.");

        if (trimmed.Length > maxLength)
            return Error.Validation(
                $"{field}_too_long",
                $"{field} must be {maxLength} characters or less."
            );

        return Result<string>.Success(trimmed);
    }

    public static Result<string?> OptionalText(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return Result.Success<string?>(null);

        if (trimmed.Length > maxLength)
            return Error.Validation(
                $"{field}_too_long",
                $"{field} must be {maxLength} characters or less."
            );

        return Result.Success<string?>(trimmed);
    }

    public static Result<string> RequiredAssetUrl(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        var safe = ValidateAssetUrl(trimmed, required: true);
        return safe.IsSuccess ? Result.Success(trimmed) : Result.Failure<string>(safe.Error);
    }

    public static Result<string?> OptionalAssetUrl(string? value)
    {
        var trimmed = value?.Trim();
        var safe = ValidateAssetUrl(trimmed, required: false);
        return safe.IsSuccess
            ? Result.Success<string?>(string.IsNullOrWhiteSpace(trimmed) ? null : trimmed)
            : Result.Failure<string?>(safe.Error);
    }

    private static Result ValidateAssetUrl(string? value, bool required)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return required
                ? Error.Validation("asset_url_required", "Asset URL is required.")
                : Result.Success();
        }

        if (value.Length > 1024)
            return Error.Validation(
                "asset_url_too_long",
                "Asset URL must be 1024 characters or less."
            );

        if (value.StartsWith("//", StringComparison.Ordinal))
            return Error.Validation(
                "asset_url_invalid",
                "Protocol-relative asset URLs are not allowed."
            );

        if (value.StartsWith("/", StringComparison.Ordinal))
        {
            return AllowedRelativePrefixes.Any(prefix =>
                value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            )
                ? Result.Success()
                : Error.Validation(
                    "asset_url_invalid",
                    "Relative asset URLs must point to an approved asset path."
                );
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return Error.Validation(
                "asset_url_invalid",
                "Asset URL must be HTTPS or an approved relative asset path."
            );

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            ? Result.Success()
            : Error.Validation("asset_url_invalid", "Asset URL must use HTTPS.");
    }
}
