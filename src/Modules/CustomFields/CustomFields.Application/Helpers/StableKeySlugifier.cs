using System.Text;

namespace CustomFields.Application.Helpers;

/// <summary>
/// Derives a machine key from a human label — Wave 6 row 6.5's backfill.
///
/// WHY C# AND NOT SQL
/// ------------------
/// This module already owns four one-shot data-migration commands, and the alternative here is three
/// dialects of the same slugifier in three <c>migrationBuilder.Sql</c> blocks that no test can reach.
/// One implementation, unit-tested, run from a command.
///
/// DETERMINISM IS THE REQUIREMENT, NOT PRETTINESS
/// ----------------------------------------------
/// The output feeds a UNIQUE index and is matched against by a re-import, so the same input must
/// always produce the same key — on every provider, in every environment, and on a re-run. That is
/// why <see cref="Slugify"/> takes no options, has no culture-sensitive step, and why de-duplication
/// walks a caller-supplied ordering rather than whatever order a query happened to return.
///
/// The result must satisfy the same grammar the create request enforces —
/// <c>^[a-z][a-z0-9_]*$</c> — because a backfilled key and a hand-authored one end up in the same
/// column and are compared with each other.
/// </summary>
public static class StableKeySlugifier
{
    /// <summary>Matches <c>FieldGroup.StableKey</c>'s column length.</summary>
    public const int MaxLength = 100;

    /// <summary>
    /// Turns a label into a key matching <c>^[a-z][a-z0-9_]*$</c>.
    ///
    /// <para>
    /// Non-alphanumerics collapse to a single underscore; leading and trailing underscores are
    /// trimmed. A result that would start with a digit is prefixed, because the grammar requires a
    /// letter first — and a label of "2026 Season" is not unusual. A label with nothing usable at all
    /// (punctuation only, or entirely non-Latin script) falls back to the caller-supplied
    /// <paramref name="fallbackSeed"/>, since an empty key cannot go in a required unique column.
    /// </para>
    ///
    /// <para>
    /// Note what this does NOT attempt: transliteration. An Arabic-only label produces the fallback
    /// rather than a guessed romanisation — a wrong transliteration is a permanent, immutable key that
    /// reads as deliberate, whereas a fallback reads as what it is and can be corrected by recreating
    /// the group.
    /// </para>
    /// </summary>
    /// <param name="label">The human label, typically <c>LabelEn</c>.</param>
    /// <param name="fallbackSeed">
    /// Used when the label yields nothing. Callers pass something stable and unique — the row's id —
    /// so two unusable labels do not collide with each other.
    /// </param>
    public static string Slugify(string? label, string fallbackSeed)
    {
        var slug = Collapse(label);

        if (slug.Length == 0)
        {
            slug = Collapse(fallbackSeed);
            // Prefixed so a seed that is all digits (or that collapses to nothing itself) still
            // satisfies the leading-letter rule. "group_" rather than "g_" because this value is
            // human-visible in an export and should read as an explanation, not an abbreviation.
            slug = slug.Length == 0 ? "group" : "group_" + slug;
        }

        if (!char.IsAsciiLetterLower(slug[0]))
        {
            slug = "g_" + slug;
        }

        return slug.Length <= MaxLength ? slug : slug[..MaxLength].TrimEnd('_');
    }

    /// <summary>
    /// Lowercases, replaces every run of non-alphanumerics with one underscore, and trims underscores
    /// from both ends.
    /// </summary>
    private static string Collapse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var pendingUnderscore = false;

        foreach (var raw in value)
        {
            // ToLowerInvariant, not ToLower: a culture-sensitive lowercase would make the key depend
            // on the server's locale, and the Turkish dotless-i alone would produce two different
            // keys for the same label on two machines.
            var c = char.ToLowerInvariant(raw);

            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c))
            {
                if (pendingUnderscore && builder.Length > 0)
                {
                    builder.Append('_');
                }
                pendingUnderscore = false;
                builder.Append(c);
            }
            else
            {
                // Flagged rather than appended, so a run of separators becomes one underscore and a
                // trailing run becomes none.
                pendingUnderscore = true;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Makes a key unique within an already-taken set by appending <c>_2</c>, <c>_3</c>, …
    ///
    /// <para>
    /// Duplicate labels are legal today and almost certainly exist, so the backfill needs a
    /// collision rule that requires no human decision. Walking a fixed order (the caller sorts by
    /// <c>CreatedAt</c> then <c>Id</c>) is what makes it idempotent: the same row gets the same suffix
    /// every time, including on a re-run.
    /// </para>
    ///
    /// <para>
    /// The suffix is applied within the length cap rather than beyond it, so a 100-character label
    /// cannot produce a 102-character key the column would reject.
    /// </para>
    /// </summary>
    /// <param name="candidate">The slug from <see cref="Slugify"/>.</param>
    /// <param name="taken">Keys already used in the same uniqueness scope. Compared case-sensitively,
    /// because the column stores lowercase keys only.</param>
    public static string MakeUnique(string candidate, ISet<string> taken)
    {
        if (!taken.Contains(candidate))
        {
            return candidate;
        }

        for (var suffix = 2; suffix < int.MaxValue; suffix++)
        {
            var tail = "_" + suffix;
            var head =
                candidate.Length + tail.Length <= MaxLength
                    ? candidate
                    : candidate[..(MaxLength - tail.Length)].TrimEnd('_');

            var attempt = head + tail;
            if (!taken.Contains(attempt))
            {
                return attempt;
            }
        }

        // Unreachable in practice -- it would need int.MaxValue groups sharing one label in one
        // entity type -- but returning a duplicate would violate the unique index, so it throws
        // rather than handing back something the caller would try to insert.
        throw new InvalidOperationException(
            $"Could not derive a unique stable key from '{candidate}'."
        );
    }
}
