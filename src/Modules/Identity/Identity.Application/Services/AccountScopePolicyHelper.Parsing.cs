using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

internal static partial class AccountScopePolicyHelper
{
    internal static bool TryValidateCidrs(
        IReadOnlyList<string>? cidrs,
        out List<string> normalized,
        out Error? error
    )
    {
        normalized = [];
        error = null;

        if (cidrs is null || cidrs.Count == 0)
            return true;

        foreach (var raw in cidrs)
        {
            var trimmed = raw?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (!SovereignAccountSecurityEvaluator.IsValidCidrEntry(trimmed))
            {
                error = Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Invalid CIDR IP allowlist entry: '{trimmed}'."
                );
                return false;
            }

            if (!normalized.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                normalized.Add(trimmed);
        }

        return true;
    }

    internal static IReadOnlyList<string> ParseStringListJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static IReadOnlyList<AccountPatScopeOptionDto> ResolveScopeDetails(
        IReadOnlyList<string> scopes,
        IReadOnlyDictionary<string, AccountPatScopeOptionDto> catalogByCode
    )
    {
        if (scopes.Count == 0)
            return [];

        var resolved = new List<AccountPatScopeOptionDto>(scopes.Count);
        foreach (var raw in scopes)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            if (catalogByCode.TryGetValue(raw, out var option))
            {
                resolved.Add(option);
                continue;
            }

            var modPrefix = ExtractModulePrefix(raw);
            var dotIdx = raw.LastIndexOf('.');
            var resource = dotIdx > 0 ? raw[..dotIdx] : raw;
            var action = dotIdx > 0 && dotIdx + 1 < raw.Length ? raw[(dotIdx + 1)..] : "";
            resolved.Add(
                new AccountPatScopeOptionDto(
                    raw,
                    raw,
                    modPrefix,
                    null,
                    false,
                    NameEn: raw,
                    NameAr: raw,
                    DescriptionEn: null,
                    DescriptionAr: null,
                    Category: modPrefix,
                    Resource: resource,
                    Action: action
                )
            );
        }

        return resolved;
    }

    private static string ExtractModulePrefix(string code)
    {
        var idx = code.IndexOfAny(['.', ':']);
        return idx > 0 ? code[..idx] : "Identity";
    }

    internal static bool TryValidateRequestedPermissions(
        IReadOnlyList<string>? requested,
        CallerCapabilityContext capability,
        bool defaultToReadOnlyWhenNull,
        out List<string> normalized,
        out Error? error
    )
    {
        normalized = [];
        error = null;

        if (requested is null || requested.Count == 0)
        {
            if (defaultToReadOnlyWhenNull)
            {
                normalized = capability
                    .EffectivePermissions.Where(static c =>
                        c.EndsWith(".view", StringComparison.OrdinalIgnoreCase)
                        || c.EndsWith(".read", StringComparison.OrdinalIgnoreCase)
                    )
                    .OrderBy(static c => c, StringComparer.OrdinalIgnoreCase)
                    .Take(5)
                    .ToList();

                if (normalized.Count == 0)
                {
                    normalized = capability
                        .EffectivePermissions.OrderBy(
                            static c => c,
                            StringComparer.OrdinalIgnoreCase
                        )
                        .Take(3)
                        .ToList();
                }
            }

            if (normalized.Count == 0)
            {
                error = Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one authorized permission scope is required."
                );
                return false;
            }

            return true;
        }

        foreach (var raw in requested)
        {
            var code = raw?.Trim();
            if (string.IsNullOrWhiteSpace(code))
                continue;

            if (code == "*" || code.EndsWith(".*", StringComparison.Ordinal))
            {
                error = Error.Forbidden(
                    "Identity.InsufficientPermissions",
                    "Wildcard permission scopes are prohibited; select explicit least-privilege permissions."
                );
                return false;
            }

            if (!capability.IsPlatformAdmin && capability.PlatformOnlyCodes.Contains(code))
            {
                error = Error.Forbidden(
                    "Identity.PlatformScopeDenied",
                    $"Scope '{code}' belongs to the Platform Control Plane and cannot be requested by a Tenant administrator."
                );
                return false;
            }

            if (!capability.EffectivePermissions.Contains(code))
            {
                error = Error.Forbidden(
                    "Identity.InsufficientPermissions",
                    $"Least-privilege violation: caller does not hold permission '{code}'."
                );
                return false;
            }

            if (!normalized.Contains(code, StringComparer.OrdinalIgnoreCase))
                normalized.Add(code);
        }

        if (normalized.Count == 0)
        {
            error = Error.Validation(
                ErrorCodes.ValidationFailed,
                "At least one valid permission scope is required."
            );
            return false;
        }

        return true;
    }
}
