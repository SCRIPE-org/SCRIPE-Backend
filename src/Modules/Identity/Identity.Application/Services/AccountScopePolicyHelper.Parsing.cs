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
}
