using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Core.Domain.ReferenceData;

/// <summary>
/// One currency in current use as legal tender.
/// </summary>
/// <param name="Code">Three uppercase letters -- the ISO 4217 alpha code, and the identity this
/// platform stores.</param>
/// <param name="Numeric">
/// Three digits, zero-padded, or null.
///
/// <para>
/// <b>Nullable for a specific and unhappy reason.</b> The only complete, current ISO 4217
/// numeric-code mapping is the one the maintenance agency publishes, and it carries no
/// redistribution licence, so it is not vendored. CLDR's mapping is redistributable but lags: four
/// currently active codes have no numeric here. Treating the absence as a data error would be
/// wrong; the currency is real, the mapping simply is not available under a licence this repository
/// can ship.
/// </para>
/// </param>
/// <param name="DisplayDigits">
/// How many decimal places this currency is normally FORMATTED with, per CLDR.
///
/// <para>
/// <b>This is not the ISO 4217 minor unit and must never be used as one.</b> CLDR deliberately
/// departs from ISO wherever the minor unit has fallen out of practical use: it reports 0 for AFN,
/// ALL, COP, HUF, IDR, IRR, KPW, LAK, LBP, MGA, MMK, PKR, SOS, SYP and YER where ISO 4217 assigns
/// 2, and 0 for IQD where ISO 4217 assigns 3. Rounding money by this field would truncate Iraqi
/// fils. Monetary precision belongs to <c>CurrencyPrecision</c> and <c>CurrencyHelper</c>, which
/// hold real ISO minor-unit tables; this field is for display only.
/// </para>
/// </param>
/// <param name="NameEn">CLDR's English display name.</param>
/// <param name="NameAr">CLDR's Arabic display name, or null where CLDR has none.</param>
/// <summary>
/// Represents the Iso4217Currency type.
/// </summary>
public sealed record Iso4217Currency(
    string Code,
    string? Numeric,
    int DisplayDigits,
    string NameEn,
    string? NameAr
);

/// <summary>
/// The vendored ISO 4217 catalog, restricted to codes in current use as legal tender. Rows live in
/// the generated <c>Iso4217CurrencyData.cs</c>.
///
/// <para>
/// <b>What this list deliberately excludes.</b> Fund codes (BOV, CHE, CHW, CLF, COU, MXV, USN, UYI,
/// UYW), precious metals (XAU, XAG, XPD, XPT), supranational units (XDR, XUA, XSU, XBA-XBD) and the
/// two placeholders (XTS "testing", XXX "no currency") are all real ISO 4217 entries and none of
/// them is a currency a tenant should be able to price a booking in. They are filtered out by
/// membership, not by a hand-maintained deny list -- see the generated file's rule.
/// </para>
///
/// <para>
/// <b>Why this exists when <c>Core.Domain.Enums.Currency</c> already does.</b> That enum is fifteen
/// members, and its own doc comment scopes it to "supported currencies for subscription pricing" --
/// it is a commercial decision about what SCRIPE bills in, not a statement about what currencies
/// exist. This catalog is the standard. Neither replaces the other.
/// </para>
///
/// <para>
/// Every derived collection is <see cref="Lazy{T}"/> for the reason spelled out on
/// <see cref="Iso3166"/>: static initializer order across a partial type's files is not guaranteed.
/// </para>
/// </summary>
public static partial class Iso4217
{
    private static readonly Lazy<IReadOnlyList<Iso4217Currency>> AllLazy = new(() =>
        new ReadOnlyCollection<Iso4217Currency>(Rows)
    );

    private static readonly Lazy<FrozenDictionary<string, Iso4217Currency>> ByCodeIndex = new(() =>
        Rows.ToFrozenDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase)
    );

    /// <summary>Every currency in current use as legal tender, ordered by code.</summary>
    public static IReadOnlyList<Iso4217Currency> All => AllLazy.Value;

    /// <summary>The currency with this alpha code, or null. Case-insensitive.</summary>
    public static Iso4217Currency? ByCode(string? code) =>
        code is not null && ByCodeIndex.Value.TryGetValue(code, out var c) ? c : null;

    /// <summary>
    /// Whether this is a currency currently in use as legal tender.
    ///
    /// <para>
    /// The check a shape validator cannot make. "ZZZ" is three uppercase letters and passes every
    /// shape rule in this codebase today; it is also not a currency, and never will be -- ISO 4217
    /// reserves the X-prefixed range for non-country codes and assigns nothing beginning ZZ. So does
    /// "AAA". Anything that stores a currency and only checks the shape is accepting those.
    /// </para>
    /// </summary>
    public static bool IsActive(string? code) => ByCode(code) is not null;

    /// <summary>
    /// The shape ISO 4217 alpha defines: exactly three ASCII letters. Anchored and
    /// case-insensitive -- membership is <see cref="IsActive"/>'s job.
    /// </summary>
    [GeneratedRegex("^[A-Za-z]{3}$", RegexOptions.CultureInvariant)]
    public static partial Regex CodeShape();

    /// <summary>The shape ISO 4217 numeric defines: exactly three digits.</summary>
    [GeneratedRegex("^[0-9]{3}$", RegexOptions.CultureInvariant)]
    public static partial Regex NumericShape();
}
