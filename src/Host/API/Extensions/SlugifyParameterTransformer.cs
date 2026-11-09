using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace API.Extensions;

/// <summary>
/// Transforms PascalCase [controller]/[action] route tokens to kebab-case
/// (e.g. "VenueProfiles" -> "venue-profiles") so every attribute-routed
/// controller resolves at the same casing the frontend's endpoint constants
/// already use. Registered globally via RouteTokenTransformerConvention in
/// ServiceExtensions.AddInfrastructureServices — see the Wave 2B Risk
/// Register (R-21) for how this gap was found and why it's app-wide, not
/// module-specific. Explicit literal route segments (e.g. "compliance/retention")
/// are untouched — only [controller]/[action] token substitution goes through this.
/// </summary>
public sealed partial class SlugifyParameterTransformer : IOutboundParameterTransformer
{
    public string? TransformOutbound(object? value)
    {
        if (value is null)
        {
            return null;
        }

        var valueString = value.ToString();
        return valueString is null
            ? null
            : KebabCaseRegex().Replace(valueString, "$1-$2").ToLowerInvariant();
    }

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex KebabCaseRegex();
}
