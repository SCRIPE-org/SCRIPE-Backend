using Core.Application.Abstractions;
using Integrations.Application.DTOs;

namespace Integrations.Application.Services;

/// <summary>
/// Shared FLS restriction union and encrypted principal summary helpers for API key read paths.
/// </summary>
public static class ApiKeyReadSecurityHelper
{
    private static readonly HashSet<string> EmptyRestricted = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Unions field restrictions across <c>"apikeys"</c> and <c>"integrations"</c> to match
    /// <c>EndpointResourceResolver.ResolveAll</c> and <c>UpdateApiKeyCommand.RestrictableResources</c>.
    /// </summary>
    public static async Task<IReadOnlySet<string>> GetRestrictedFieldsUnionAsync(
        IRestrictedFieldsResolver? resolver,
        CancellationToken ct
    )
    {
        if (resolver is null)
            return EmptyRestricted;

        var apiKeys = await resolver.GetRestrictedFieldsAsync("apikeys", ct);
        var integrations = await resolver.GetRestrictedFieldsAsync("integrations", ct);

        if (apiKeys.Count == 0 && integrations.Count == 0)
            return EmptyRestricted;

        var union = new HashSet<string>(apiKeys, StringComparer.OrdinalIgnoreCase);
        union.UnionWith(integrations);
        return union;
    }

    /// <summary>
    /// Resolves a tenant-scoped principal summary via <see cref="IUserReader"/> with encrypted ID
    /// and FLS-aware email suppression. Never exposes raw GUIDs.
    /// </summary>
    public static async Task<ApiKeyPrincipalSummary?> ResolvePrincipalAsync(
        Guid tenantId,
        Guid? userId,
        IUserReader? userReader,
        IIdEncryptionService idEncryption,
        IReadOnlySet<string> restrictedFields,
        CancellationToken ct
    )
    {
        if (userId is not Guid id || id == Guid.Empty || userReader is null)
            return null;

        var result = await userReader.GetByIdAsync(tenantId, id, ct);
        if (!result.IsSuccess || result.Value is null)
            return null;

        var summary = result.Value;
        var hideEmail =
            restrictedFields.Contains("ownerEmail") || restrictedFields.Contains("email");
        var displayName = !string.IsNullOrWhiteSpace(summary.Username)
            ? summary.Username
            : hideEmail
                ? "User"
                : summary.Email;

        return new ApiKeyPrincipalSummary(
            UserId: idEncryption.Encrypt(summary.UserId),
            DisplayName: displayName,
            Email: hideEmail ? null : summary.Email,
            Initials: BuildInitials(displayName)
        );
    }

    /// <summary>Builds a 1–2 character avatar monogram from a username or display label.</summary>
    public static string BuildInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "U";

        var tokens = name.Split(
            [' ', '.', '_', '-', '@'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        if (tokens.Length >= 2)
            return string.Concat(char.ToUpperInvariant(tokens[0][0]), char.ToUpperInvariant(tokens[1][0]));

        var first = tokens.Length == 1 ? tokens[0] : name.Trim();
        return first.Length >= 2
            ? string.Concat(char.ToUpperInvariant(first[0]), char.ToUpperInvariant(first[1]))
            : char.ToUpperInvariant(first[0]).ToString();
    }
}
