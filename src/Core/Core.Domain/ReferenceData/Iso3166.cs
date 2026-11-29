using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Core.Domain.ReferenceData;

/// <summary>
/// One ISO 3166-1 officially-assigned country or territory.
/// </summary>
/// <param name="Alpha2">
/// Two uppercase letters. The identity this platform uses everywhere: it is what a stored value
/// holds, what the option-set item key is, and what every flag asset in every UI library is keyed
/// by -- which is why the country option set leaves <c>IconKey</c> empty rather than inventing a
/// second flag naming scheme on top of a code that already is one.
/// </param>
/// <param name="Alpha3">Three uppercase letters.</param>
/// <param name="Numeric">Three digits, zero-padded -- "004", not "4".</param>
/// <param name="NameEn">
/// CLDR's English display name, not the ISO short name: CLDR says "Antigua &amp; Barbuda" where
/// ISO says "Antigua and Barbuda". CLDR's is the one a UI is expected to show.
/// </param>
/// <param name="NameAr">
/// CLDR's Arabic display name. Nullable because the type cannot promise CLDR has one, though for
/// officially-assigned codes it always does today -- which the integrity tests pin, so a CLDR
/// upgrade that dropped one would fail rather than ship a half-translated list.
/// </param>
/// <summary>
/// Represents the Iso3166Country type.
/// </summary>
public sealed record Iso3166Country(
    string Alpha2,
    string Alpha3,
    string Numeric,
    string NameEn,
    string? NameAr
);

/// <summary>
/// The vendored ISO 3166-1 catalog. Rows live in the generated <c>Iso3166CountryData.cs</c>; the
/// lookups and shape rules live here so a regeneration never has to rewrite hand-authored code.
///
/// <para>
/// <b>A closed set held in code, exactly as <c>ValidatorKind</c> and its preset library are.</b>
/// The alternative shapes were considered and rejected: an embedded resource has no precedent
/// anywhere in this repository -- a grep for <c>EmbeddedResource</c> across every csproj returns
/// nothing -- and a database table alone cannot serve a shape validator, which runs per request and
/// must not take a round trip to decide whether "EG" is a country. The seeded platform option set
/// is a projection of this catalog, not its home.
/// </para>
///
/// <para>
/// <b>Every derived collection is <see cref="Lazy{T}"/> on purpose.</b> The rows are declared in
/// the other half of this partial class, and the order in which static field initializers run
/// across the files of a partial type is not guaranteed -- a plain initializer here could observe
/// <c>Rows</c> as null. A Lazy field captures only a lambda, so the read happens on first use,
/// when both halves are certainly initialized.
/// </para>
/// </summary>
public static partial class Iso3166
{
    private static readonly Lazy<IReadOnlyList<Iso3166Country>> AllLazy = new(() =>
        new ReadOnlyCollection<Iso3166Country>(Rows)
    );

    // Frozen rather than Dictionary: built once at first use and then only read, which is exactly
    // the access pattern FrozenDictionary is optimized for.
    private static readonly Lazy<FrozenDictionary<string, Iso3166Country>> ByAlpha2Index = new(() =>
        Rows.ToFrozenDictionary(c => c.Alpha2, StringComparer.OrdinalIgnoreCase)
    );

    private static readonly Lazy<FrozenDictionary<string, Iso3166Country>> ByAlpha3Index = new(() =>
        Rows.ToFrozenDictionary(c => c.Alpha3, StringComparer.OrdinalIgnoreCase)
    );

    /// <summary>
    /// Every officially-assigned code, ordered by alpha-2. See the generated file's header for how
    /// that membership is derived from CLDR, and why it lands on exactly 249 rows.
    /// </summary>
    public static IReadOnlyList<Iso3166Country> All => AllLazy.Value;

    /// <summary>The country with this alpha-2 code, or null. Case-insensitive.</summary>
    public static Iso3166Country? ByAlpha2(string? code) =>
        code is not null && ByAlpha2Index.Value.TryGetValue(code, out var c) ? c : null;

    /// <summary>The country with this alpha-3 code, or null. Case-insensitive.</summary>
    public static Iso3166Country? ByAlpha3(string? code) =>
        code is not null && ByAlpha3Index.Value.TryGetValue(code, out var c) ? c : null;

    /// <summary>
    /// Whether this is a real, currently-assigned ISO 3166-1 alpha-2 code.
    ///
    /// <para>
    /// The distinction this method exists to draw: a shape check accepts "ZZ" because it is two
    /// letters, and ZZ is a user-assigned code no country will ever hold. Membership is the check a
    /// stored value deserves; shape is only what you fall back to when you have no list.
    /// </para>
    /// </summary>
    public static bool IsAssignedAlpha2(string? code) => ByAlpha2(code) is not null;

    /// <summary>Whether this is a real, currently-assigned ISO 3166-1 alpha-3 code.</summary>
    public static bool IsAssignedAlpha3(string? code) => ByAlpha3(code) is not null;

    /// <summary>
    /// The shape ISO 3166-1 alpha-2 defines: exactly two ASCII letters. Anchored and
    /// case-insensitive -- membership is <see cref="IsAssignedAlpha2"/>'s job, not this one's.
    /// </summary>
    [GeneratedRegex("^[A-Za-z]{2}$", RegexOptions.CultureInvariant)]
    public static partial Regex Alpha2Shape();

    /// <summary>The shape ISO 3166-1 alpha-3 defines: exactly three ASCII letters.</summary>
    [GeneratedRegex("^[A-Za-z]{3}$", RegexOptions.CultureInvariant)]
    public static partial Regex Alpha3Shape();

    /// <summary>The shape ISO 3166-1 numeric defines: exactly three digits.</summary>
    [GeneratedRegex("^[0-9]{3}$", RegexOptions.CultureInvariant)]
    public static partial Regex NumericShape();
}
