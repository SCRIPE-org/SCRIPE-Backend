using Core.Domain.ReferenceData;

namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>One desired item in a platform option set, before it meets the database.</summary>
/// <param name="Key">The standard's own code. This is the identity that survives every revision.</param>
/// <param name="SortOrder">
/// Zero-based position. Assigned by the catalog rather than left to the reader, because a select
/// that renders in a different order on every provider is a bug an admin cannot diagnose.
/// </param>
/// <summary>
/// Represents the PlatformOptionSetItemSpec type.
/// </summary>
public sealed record PlatformOptionSetItemSpec(
    string Key,
    string LabelEn,
    string? LabelAr,
    int SortOrder
);

/// <summary>One desired platform option set, before it meets the database.</summary>
/// <param name="StableKey">
/// The portable identity. Named after the standard, not after a product concept: this set IS ISO
/// 3166-1, and a set called "countries" would invite a second, differently-scoped country list
/// later with no way to tell which one an export meant.
/// </param>
/// <param name="Description">
/// Carries the source, licence and revision. The seeder rewrites it whenever the vendored revision
/// moves, so an administrator can read which CLDR release produced the list they are looking at
/// without opening the repository -- and so the revision is recorded somewhere the database itself
/// can be queried for.
/// </param>
/// <summary>
/// Represents the PlatformOptionSetSpec type.
/// </summary>
public sealed record PlatformOptionSetSpec(
    string StableKey,
    string LabelEn,
    string? LabelAr,
    string Description,
    IReadOnlyList<PlatformOptionSetItemSpec> Items
);

/// <summary>
/// Projects the vendored reference-data catalogs in <c>Core.Domain.ReferenceData</c> into the
/// platform option sets Wave 3.5 asks for -- "country, nationality, currency, locale and timezone
/// as selects, not as types".
///
/// <para>
/// <b>Nationality is deliberately NOT a separate set.</b> It is the same ISO 3166-1 list under a
/// different question, and shipping it twice is exactly the duplication that shared option sets
/// exist to prevent -- the Wave 3.5 pre-plan analysis called this out as a trap. A nationality
/// field binds to <see cref="Countries"/> like any other field: one list, one revision, one place
/// a rename lands. The only thing a separate set would add is a demonym list ("Egyptian" rather
/// than "Egypt"), and no redistributable source ties demonyms to ISO 3166-1 codes, so inventing
/// one here would mean hand-authoring 249 English and Arabic adjectives and calling them a
/// standard.
/// </para>
///
/// <para>
/// <b>Timezone is deliberately not here either.</b> IANA tz is the one standard of the four that
/// already has a working enumeration path -- <c>Intl.supportedValuesOf</c> on the frontend, and
/// <c>TimeZoneInfo.GetSystemTimeZones</c> server-side -- so it was never part of the "no in-repo
/// source" prerequisite this seeder closes. It is also the one list that must NOT be frozen into a
/// vendored snapshot: tzdata revises several times a year and the runtime is already tracking it.
/// </para>
///
/// <para>
/// <b>Labels are bilingual because the columns are.</b> <c>OptionSetItem.LabelAr</c> exists and
/// every other seeded catalog in this repository populates its Arabic column; a country list that
/// only spoke English would be the one platform list an Arabic-language tenant could not read.
/// </para>
/// </summary>
public static class PlatformOptionSetCatalog
{
    /// <summary>
    /// Stable key of the ISO 3166-1 country set. A constant rather than a literal because both the
    /// seeder and its tests name it, and because a field binding to it by key -- which is how an
    /// imported schema bundle binds -- needs one spelling of it.
    /// </summary>
    public const string CountriesStableKey = "iso-3166-1-countries";

    /// <summary>Stable key of the ISO 4217 currency set.</summary>
    public const string CurrenciesStableKey = "iso-4217-currencies";

    /// <summary>Stable key of the BCP 47 language set.</summary>
    public const string LanguagesStableKey = "bcp-47-languages";

    /// <summary>
    /// Countries and territories, ordered by English name -- the order a select renders in, not the
    /// order the codes sort in. "Afghanistan" first, not "AD".
    ///
    /// <para>
    /// <c>IconKey</c> is left unset on every item on purpose. The item key already IS the flag
    /// identifier: every flag asset set in existence is keyed by ISO 3166-1 alpha-2, including the
    /// one this platform's frontend already ships. Writing "flag-eg" into IconKey would mint a
    /// second naming scheme that no renderer reads.
    /// </para>
    /// </summary>
    public static PlatformOptionSetSpec Countries() =>
        new(
            CountriesStableKey,
            "Countries (ISO 3166-1)",
            "الدول (ISO 3166-1)",
            "Countries and territories with an officially-assigned ISO 3166-1 code. Keyed by alpha-2. "
                + ReferenceDataProvenance.CldrStamp,
            Iso3166
                .All.OrderBy(c => c.NameEn, StringComparer.Ordinal)
                .Select((c, i) => new PlatformOptionSetItemSpec(c.Alpha2, c.NameEn, c.NameAr, i))
                .ToList()
        );

    /// <summary>
    /// Currencies in current use as legal tender, ordered by code -- currency pickers are read by
    /// code, and "AED, AFN, ALL" is what a user scans for.
    /// </summary>
    public static PlatformOptionSetSpec Currencies() =>
        new(
            CurrenciesStableKey,
            "Currencies (ISO 4217)",
            "العملات (ISO 4217)",
            "Currencies in current use as legal tender. Fund codes, precious metals and the XTS/XXX "
                + "placeholders are excluded. Keyed by alpha code. "
                + ReferenceDataProvenance.CldrStamp,
            Iso4217
                .All.OrderBy(c => c.Code, StringComparer.Ordinal)
                .Select(
                    (c, i) =>
                        new PlatformOptionSetItemSpec(
                            c.Code,
                            // The code in the label, not only in the key: a currency select whose rows read
                            // "Egyptian Pound" forces the reader to already know which of the pounds that is.
                            $"{c.Code} — {c.NameEn}",
                            c.NameAr is null ? null : $"{c.Code} — {c.NameAr}",
                            i
                        )
                )
                .ToList()
        );

    /// <summary>
    /// Languages, ordered by English name. What Wave 3.5 calls "locale": see
    /// <see cref="Bcp47"/> for why the primary-language subtag layer is the only part of BCP 47
    /// that can be a select at all.
    /// </summary>
    public static PlatformOptionSetSpec Languages() =>
        new(
            LanguagesStableKey,
            "Languages (BCP 47)",
            "اللغات (BCP 47)",
            "Non-deprecated two-letter BCP 47 primary-language subtags. Region-qualified tags such as "
                + "en-GB are compositions and are not enumerated. Keyed by subtag. "
                + ReferenceDataProvenance.IanaStamp,
            Bcp47
                .AllLanguages.OrderBy(l => l.NameEn, StringComparer.Ordinal)
                .Select((l, i) => new PlatformOptionSetItemSpec(l.Subtag, l.NameEn, l.NameAr, i))
                .ToList()
        );

    /// <summary>Every platform option set this seeder owns, in seed order.</summary>
    public static IReadOnlyList<PlatformOptionSetSpec> All() =>
        [Countries(), Currencies(), Languages()];
}
