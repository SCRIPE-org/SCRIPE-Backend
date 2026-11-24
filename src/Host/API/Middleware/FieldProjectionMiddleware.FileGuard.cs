using Core.Application.DataExchange;

namespace API.Middleware;

public partial class FieldProjectionMiddleware
{
    /// <summary>
    /// Route prefixes that return a FILE and are known NOT to apply field-level security — finding
    /// F-4. This is a frozen inventory of existing debt, not a permission list.
    /// </summary>
    private static readonly string[] FileResponseEndpointsWithoutFieldSecurity =
    [
        "/compliance/dsr", // DSR export bundle — subject-scoped by construction
        "/compliance/reports", // regulator report PDFs
        "/analytics", // analytics export + report PDF
        "/invoices", // invoice PDFs
        "/subscriptions", // subscription + commission exports
        "/downloads", // media file streaming
    ];

    /// <summary>
    /// Turns a silent field-level-security bypass on a file response into a loud one.
    /// Outside Production this throws; in Production it logs an error.
    /// </summary>
    private void GuardUnenforcedFileResponse(
        HttpContext context,
        string? resource,
        int restrictedFieldCount
    )
    {
        if (
            restrictedFieldCount == 0
            || context.Response.StatusCode < 200
            || context.Response.StatusCode >= 300
        )
        {
            return;
        }

        var contentType = context.Response.ContentType ?? string.Empty;

        // A JSON response was handled above. An empty content type is a body-less response
        // (204/304), which carries no fields to strip.
        if (contentType.Length == 0 || contentType.Contains("application/json"))
        {
            return;
        }

        // DataTransfer and other streaming handlers that explicitly enforce IRestrictedFieldsResolver
        // + ICustomFieldRestrictionResolver on cell output set this per-request flag.
        if (
            context.Items.TryGetValue(FieldLevelSecurityKeys.SelfEnforced, out var selfEnforced)
            && selfEnforced is true
        )
        {
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        var inventoried = FileResponseEndpointsWithoutFieldSecurity.Any(prefix =>
            MatchesInventoryPrefix(path, prefix)
        );

        if (inventoried)
        {
            _logger.LogWarning(
                "FLS: '{Path}' returned {ContentType} to a caller with {Count} restricted field(s) on "
                    + "resource '{Resource}'. This endpoint is in the known-unenforced inventory (finding "
                    + "F-4) -- field-level security must be applied in its handler.",
                path,
                contentType,
                restrictedFieldCount,
                resource
            );
            return;
        }

        var message =
            $"Field-level security was not applied: '{path}' returned '{contentType}' to a caller with "
            + $"{restrictedFieldCount} restricted field(s) on resource '{resource}'. This middleware "
            + "enforces FLS by rewriting a JSON body and cannot do so for a file response. Apply the "
            + "restricted-field set inside the handler that builds this response (see "
            + "GetEntityCustomFieldValuesQueryHandler), or -- only if the response provably contains "
            + "no restrictable field -- add its route prefix to "
            + "FieldProjectionMiddleware.FileResponseEndpointsWithoutFieldSecurity with a reason.";

        if (_environment.IsProduction())
        {
            _logger.LogError("FLS: {Message}", message);
            return;
        }

        throw new InvalidOperationException(message);
    }

    private static bool MatchesInventoryPrefix(string path, string prefix)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(prefix))
            return false;

        var normalized = StripApiVersionPrefix(path);
        return normalized.Equals(prefix, StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripApiVersionPrefix(string path)
    {
        var trimmed = path.Trim();
        if (!trimmed.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var afterApi = trimmed["/api".Length..];
        // Strip optional /v{number...} segment (e.g., /v1, /v1.0, /v2)
        if (
            afterApi.Length >= 3
            && (afterApi[1] == 'v' || afterApi[1] == 'V')
            && char.IsDigit(afterApi[2])
        )
        {
            var nextSlash = afterApi.IndexOf('/', 1);
            return nextSlash >= 0 ? afterApi[nextSlash..] : "/";
        }

        return afterApi;
    }
}
