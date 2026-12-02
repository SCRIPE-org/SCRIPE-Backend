using System.Text.Json;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Claim bag, JSON flattening, claim-mapping evaluation and MFA/email-verification checks for <see cref="OidcClientService"/>.
/// </summary>
public sealed partial class OidcClientService
{
    private static readonly HashSet<string> MfaAmrValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "mfa",
        "hwk",
        "otp",
        "swk",
        "fido",
    };

    private static readonly string[] MfaAcrMarkers = ["mfa", "2fa", "multifactor", "multi-factor"];

    private sealed class ClaimBag
    {
        private readonly Dictionary<string, List<string>> _values = new(StringComparer.Ordinal);

        public void Add(string type, string value)
        {
            if (!_values.TryGetValue(type, out var list))
                _values[type] = list = [];
            list.Add(value);
        }

        public string? First(string type) =>
            _values.TryGetValue(type, out var list) && list.Count > 0 ? list[0] : null;

        public IReadOnlyList<string> All(string type) =>
            _values.TryGetValue(type, out var list) ? list : [];

        public bool IsTrue(string type) =>
            All(type).Any(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));

        public bool Has(string type) => _values.ContainsKey(type);

        public IEnumerable<string> Keys => _values.Keys.ToList();
    }

    private static bool IsEmailVerified(ClaimBag claims, Dictionary<string, string> mapping)
    {
        var mapped = GetClaimValue(claims, mapping, "email_verified");
        return string.Equals(mapped, "true", StringComparison.OrdinalIgnoreCase)
            // Entra ID "email domain owner verified" optional claim.
            || claims.IsTrue("xms_edov");
    }

    private static bool IsMfaSatisfied(ClaimBag claims)
    {
        if (claims.All("amr").Any(MfaAmrValues.Contains))
            return true;

        return claims
            .All("acr")
            .Any(acr =>
                MfaAcrMarkers.Any(marker =>
                    acr.Contains(marker, StringComparison.OrdinalIgnoreCase)
                )
                || string.Equals(acr, "phr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(acr, "phrh", StringComparison.OrdinalIgnoreCase)
            );
    }

    private static void MergeMissing(ClaimBag target, ClaimBag source)
    {
        foreach (var key in source.Keys)
        {
            if (target.Has(key))
                continue;
            foreach (var value in source.All(key))
                target.Add(key, value);
        }
    }

    private static ClaimBag Flatten(JsonElement element)
    {
        var bag = new ClaimBag();
        if (element.ValueKind != JsonValueKind.Object)
            return bag;

        foreach (var property in element.EnumerateObject())
        {
            switch (property.Value.ValueKind)
            {
                case JsonValueKind.String:
                    bag.Add(property.Name, property.Value.GetString() ?? string.Empty);
                    break;
                case JsonValueKind.Number:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    bag.Add(property.Name, property.Value.ToString());
                    break;
                case JsonValueKind.Array:
                    foreach (var item in property.Value.EnumerateArray())
                    {
                        if (item.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                            bag.Add(property.Name, item.ToString());
                    }

                    break;
            }
        }

        return bag;
    }

    private static Dictionary<string, string> ParseClaimMapping(string? claimMappingJson)
    {
        if (string.IsNullOrWhiteSpace(claimMappingJson))
            return new Dictionary<string, string>();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(claimMappingJson)
                ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Identity provider claim mapping is not valid JSON"
            );
        }
    }

    private static string? GetClaimValue(
        ClaimBag claims,
        Dictionary<string, string> mapping,
        string standardClaimName
    )
    {
        if (mapping.TryGetValue(standardClaimName, out var mappedName))
        {
            var mapped = claims.First(mappedName);
            if (mapped is not null)
                return mapped;
        }

        return claims.First(standardClaimName);
    }
}
