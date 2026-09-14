namespace Core.Domain.ReferenceData;

/// <summary>
/// Where every vendored reference-data catalog in this folder came from, under what licence, and
/// at which revision.
///
/// <para>
/// <b>Constants rather than prose, because two things read them.</b> The seeder writes the
/// revision string into each platform option set's <c>Description</c>, so an administrator looking
/// at a country list in the admin surface can see which CLDR release produced it without opening
/// the repository. And the integrity tests assert against these values, so bumping a catalog
/// without bumping its revision fails the build rather than shipping a list that lies about its
/// own provenance.
/// </para>
///
/// <para>
/// The verbatim licence texts live in THIRD_PARTY_NOTICES.md next to this file. The Unicode
/// licence requires its notice to appear either with the data files or in associated
/// documentation; that file is the associated documentation.
/// </para>
/// </summary>
public static class ReferenceDataProvenance
{
    /// <summary>
    /// Unicode CLDR release that produced <see cref="Iso3166"/> and <see cref="Iso4217"/>, and the
    /// Arabic labels in <see cref="Bcp47"/>.
    /// </summary>
    public const string CldrRelease = "48";

    /// <summary>
    /// The exact <c>unicode-org/cldr-json</c> tag fetched, which is what makes a regeneration
    /// reproducible -- "CLDR 48" alone would not, since a release is re-tagged for tz updates.
    /// </summary>
    public const string CldrJsonTag = "48.2.1";

    /// <summary>
    /// The <c>unicode-org/cldr</c> tag fetched for <c>supplementalData.xml</c>, which carries the
    /// ISO 4217 numeric-code mapping that cldr-json does not publish.
    /// </summary>
    public const string CldrTag = "release-48-1";

    /// <summary>SPDX identifier for the CLDR licence. Permits redistribution with the notice.</summary>
    public const string CldrLicence = "Unicode-3.0";

    /// <summary>
    /// The IANA Language Subtag Registry's own <c>File-Date</c> field, which is how that registry
    /// versions itself -- there is no release number.
    /// </summary>
    public const string IanaSubtagRegistryFileDate = "2026-08-08";

    /// <summary>
    /// One line naming the source and revision, for the seeded option set's Description. Kept
    /// under the 1000-character column, with room for the set's own sentence in front of it.
    /// </summary>
    public static string CldrStamp =>
        $"Source: Unicode CLDR {CldrRelease} (cldr-json {CldrJsonTag}), licence {CldrLicence}.";

    /// <summary>As <see cref="CldrStamp"/>, for the catalog derived from the IANA registry.</summary>
    public static string IanaStamp =>
        $"Source: IANA Language Subtag Registry, File-Date {IanaSubtagRegistryFileDate}; "
        + $"Arabic labels from Unicode CLDR {CldrRelease}.";
}
