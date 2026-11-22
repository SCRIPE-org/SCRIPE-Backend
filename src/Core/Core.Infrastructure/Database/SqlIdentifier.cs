namespace Core.Infrastructure.Database;

using System.Text.RegularExpressions;

/// <summary>
/// Guards dynamically built DDL. Identifiers (schema/table names) cannot be bound as SQL parameters,
/// so any value interpolated into DDL must first pass this strict allow-list check.
/// </summary>
public static partial class SqlIdentifier
{
    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex Safe();

    /// <summary>
    /// Returns <paramref name="identifier"/> when it is a plain SQL identifier
    /// (letters, digits, underscore; max 63 chars; not starting with a digit).
    /// </summary>
    /// <param name="identifier">Schema or object name taken from configuration or the EF model.</param>
    /// <returns>The same value, unchanged.</returns>
    /// <exception cref="ArgumentException">The value could be used to inject SQL.</exception>
    public static string Require(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || !Safe().IsMatch(identifier))
            throw new ArgumentException(
                "Unsafe SQL identifier rejected. Only letters, digits and underscores are allowed.",
                nameof(identifier)
            );

        return identifier;
    }

    /// <summary>
    /// Same as <see cref="Require"/> but passes null/empty through for optional schemas.
    /// </summary>
    /// <param name="identifier">Optional schema name.</param>
    /// <returns>The validated identifier, or null when none was supplied.</returns>
    public static string? RequireOptional(string? identifier) =>
        string.IsNullOrWhiteSpace(identifier) ? null : Require(identifier);
}
