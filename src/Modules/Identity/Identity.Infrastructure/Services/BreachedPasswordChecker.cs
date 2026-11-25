using System.Collections.Frozen;
using System.Reflection;
using System.Text;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Evaluates candidate passwords against the embedded breached-password denylist
/// and principal/workspace context identifiers using NFKC normalization without truncating
/// spaces or Unicode characters.
/// </summary>
internal static class BreachedPasswordChecker
{
    private const string ResourceName = "Identity.Infrastructure.Resources.breached-passwords.txt";

    private static readonly Lazy<FrozenSet<string>> Denylist = new(LoadDenylist);

    /// <summary>Returns the count of loaded denylist entries (primarily for diagnostics and tests).</summary>
    internal static int DenylistCount => Denylist.Value.Count;

    /// <summary>
    /// Returns true if the NFKC-normalized lowercase candidate appears in the breached denylist
    /// or consists solely of a single repeated character.
    /// </summary>
    internal static bool IsBreached(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var normalized = password.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        if (Denylist.Value.Contains(normalized))
        {
            return true;
        }

        return normalized.Length >= 4 && HasOnlyOneDistinctCharacter(normalized);
    }

    /// <summary>
    /// Returns true if the password contains any qualifying personal or workspace token
    /// (username, email local-part, first/last name, tenant code/name, or platform brand).
    /// </summary>
    internal static bool ContainsContextIdentifier(
        string password,
        PasswordValidationContext? context
    )
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var normalizedPassword = password.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        if (normalizedPassword.Contains("scripe", StringComparison.Ordinal))
        {
            return true;
        }

        if (context is null)
        {
            return false;
        }

        foreach (var token in ExtractContextTokens(context))
        {
            if (normalizedPassword.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> ExtractContextTokens(PasswordValidationContext context)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Collect(string? raw, int minLength = 4, bool splitEmail = false)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return;
            }

            var source = raw;
            if (splitEmail)
            {
                var atIdx = raw.IndexOf('@');
                source = atIdx > 0 ? raw[..atIdx] : raw;
            }

            var whole = source.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            if (whole.Length >= minLength && seen.Add(whole))
            {
                // Yield via yielded loop below.
            }

            foreach (
                var part in source.Split(
                    ['.', '_', '-', '+', ' ', '@'],
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                var normalized = part.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
                if (normalized.Length >= minLength)
                {
                    seen.Add(normalized);
                }
            }
        }

        Collect(context.Username, minLength: 4);
        Collect(context.Email, minLength: 4, splitEmail: true);
        Collect(context.FirstName, minLength: 4);
        Collect(context.LastName, minLength: 4);
        Collect(context.TenantName, minLength: 4);
        Collect(context.TenantCode, minLength: 3);

        return seen;
    }

    private static bool HasOnlyOneDistinctCharacter(string value)
    {
        var first = value[0];
        for (var i = 1; i < value.Length; i++)
        {
            if (value[i] != first)
            {
                return false;
            }
        }

        return true;
    }

    private static FrozenSet<string> LoadDenylist()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return FrozenSet<string>.Empty;
        }

        var entries = new HashSet<string>(StringComparer.Ordinal);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            entries.Add(trimmed.Normalize(NormalizationForm.FormKC).ToLowerInvariant());
        }

        return entries.ToFrozenSet(StringComparer.Ordinal);
    }
}
