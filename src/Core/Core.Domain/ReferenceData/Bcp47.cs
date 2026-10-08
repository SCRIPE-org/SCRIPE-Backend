using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Core.Domain.ReferenceData;

/// <summary>
/// One non-deprecated two-letter primary-language subtag from the IANA Language Subtag Registry.
/// </summary>
/// <param name="Subtag">Two lowercase letters -- the registry's own canonical casing for a language
/// subtag, and the identity this platform stores.</param>
/// <param name="NameEn">
/// The registry's first Description. The registry gives several for some subtags ("Spanish",
/// "Castilian"; "Dutch", "Flemish") and the first is the conventional one.
/// </param>
/// <param name="NameAr">CLDR's Arabic display name for the same subtag, or null where CLDR has
/// none -- which happens for a handful of the more obscure subtags.</param>
/// <param name="Scope">
/// The registry's Scope field: "macrolanguage" or "collection", or null for an individual language.
/// Carried rather than filtered on, because "which languages does a person speak" and "which
/// languages can this platform be translated into" want different answers, and the caller is the
/// only one who knows which question is being asked.
/// </param>
/// <summary>
/// Represents the Bcp47Language type.
/// </summary>
public sealed record Bcp47Language(
    string Subtag,
    string NameEn,
    string? NameAr,
    string? Scope);

/// <summary>
/// The vendored BCP 47 language-subtag catalog. Rows live in the generated
/// <c>Bcp47LanguageData.cs</c>.
///
/// <para>
/// <b>BCP 47 cannot be enumerated, and this is the honest subset.</b> BCP 47 is a grammar, not a
/// list: "en", "en-GB" and "en-Latn-GB-u-ca-gregory" are all well-formed tags, so "the list of BCP
/// 47 values" does not exist. What does exist, and is what a locale select actually needs, is the
/// primary-language subtag layer -- and within it the two-letter (ISO 639-1) forms, which are the
/// ~184 languages every language picker in the world offers. The registry's other ~8,000
/// three-letter ISO 639-3 subtags are real BCP 47 and are deliberately excluded: no select can
/// render them usefully, and offering them would mean shipping a control nobody can operate.
/// </para>
///
/// <para>
/// <b>Region-qualified tags are not in this catalog either.</b> "en-GB" is a composition of a
/// language subtag and an ISO 3166-1 region subtag, and both halves are vendored here -- see
/// <see cref="Iso3166"/>. Enumerating the cross product would be 45,000 rows of mostly nonsense.
/// A field that genuinely needs region-qualified locales composes them; it does not pick them from
/// a list.
/// </para>
///
/// <para>
/// Every derived collection is <see cref="Lazy{T}"/> for the reason spelled out on
/// <see cref="Iso3166"/>: static initializer order across a partial type's files is not guaranteed.
/// </para>
/// </summary>
public static partial class Bcp47
{
    private static readonly Lazy<IReadOnlyList<Bcp47Language>> AllLazy =
        new(() => new ReadOnlyCollection<Bcp47Language>(Rows));

    private static readonly Lazy<FrozenDictionary<string, Bcp47Language>> BySubtagIndex =
        new(() => Rows.ToFrozenDictionary(l => l.Subtag, StringComparer.OrdinalIgnoreCase));

    /// <summary>Every non-deprecated two-letter language subtag, ordered by subtag.</summary>
    public static IReadOnlyList<Bcp47Language> AllLanguages => AllLazy.Value;

    /// <summary>The language with this two-letter subtag, or null. Case-insensitive, because BCP 47
    /// tags are case-insensitive even though the registry canonicalizes language subtags to
    /// lowercase.</summary>
    public static Bcp47Language? BySubtag(string? subtag) =>
        subtag is not null && BySubtagIndex.Value.TryGetValue(subtag, out var l) ? l : null;

    /// <summary>
    /// Whether this is a registered, non-deprecated two-letter language subtag.
    ///
    /// <para>
    /// Deprecated subtags are absent from the catalog on purpose -- the registry marks six of them
    /// (bh, in, iw, ji, jw, mo), each naming its replacement, so accepting one would let a tenant
    /// store a tag the standard has already retired and that a downstream consumer is entitled to
    /// reject.
    /// </para>
    /// </summary>
    public static bool IsRegisteredLanguage(string? subtag) => BySubtag(subtag) is not null;

    /// <summary>
    /// The shape a BCP 47 primary-language subtag defines: two to eight ASCII letters. Wider than
    /// this catalog's membership on purpose -- the shape rule belongs to the standard, and a
    /// three-letter subtag is well-formed BCP 47 even though it is not in
    /// <see cref="AllLanguages"/>.
    /// </summary>
    [GeneratedRegex("^[A-Za-z]{2,8}$", RegexOptions.CultureInvariant)]
    public static partial Regex LanguageSubtagShape();
}
