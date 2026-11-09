using System.Globalization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.TypeChange;

/// <summary>How a conversion between two value types behaves before any row is touched.</summary>
/// <summary>
/// Represents the ConversionKind type.
/// </summary>
public enum ConversionKind
{
    /// <summary>
    /// Same type in and out. Nothing to do, and the job should refuse rather than walk the table.
    /// </summary>
    NoChange = 0,

    /// <summary>
    /// Every valid source value has an exact target representation. The conversion cannot lose
    /// information for any row, so it needs no confirmation.
    /// </summary>
    Lossless = 1,

    /// <summary>
    /// Some source values convert exactly and some cannot. Requires explicit confirmation, and the
    /// job must report per-row which ones failed rather than quietly clearing them.
    /// </summary>
    Lossy = 2,

    /// <summary>
    /// No defensible mapping exists. REFUSED outright, never offered with a force flag. A colour is
    /// not a duration and pretending otherwise would write nonsense into real records.
    /// </summary>
    Impossible = 3,
}

/// <summary>What happened to one row.</summary>
/// <param name="Converted">True when the target columns were written.</param>
/// <param name="Reason">Null on success; otherwise why this row could not convert.</param>
/// <summary>
/// Represents the RowConversionResult type.
/// </summary>
public sealed record RowConversionResult(bool Converted, string? Reason)
{
    public static readonly RowConversionResult Ok = new(true, null);

    public static RowConversionResult Failed(string reason) => new(false, reason);
}

/// <summary>
/// The conversion rules for Wave 6 row 6.2's field type-change job — which type changes are allowed,
/// and what each one does to a single stored value.
///
/// <para>
/// Pure and EF-free, so the whole matrix can be tested exhaustively against plain objects. The job
/// that walks the table owns batching, snapshots and transactions; this owns only the question "what
/// should this one value become".
/// </para>
///
/// <para>
/// <b>The matrix is deliberately small, and everything not named is refused.</b> Seventeen value
/// types make 272 ordered pairs, and the overwhelming majority have no defensible meaning — a Colour
/// is not a Duration, a Phone is not a Rating. Enumerating the handful that do, and returning
/// <see cref="ConversionKind.Impossible"/> for everything else, is the only shape that fails safe as
/// new types are added: a new type is automatically unconvertible until somebody deliberately writes
/// its rules, rather than silently inheriting a permissive default.
/// </para>
/// </summary>
public static class ValueTypeConversion
{
    /// <summary>The width of <c>EntityFieldValue.ValueText</c>. Why LongText to Text is lossy.</summary>
    public const int TextMaxLength = 4000;

    /// <summary>
    /// Classifies a type change before any data is read, so the caller can refuse, warn, or proceed.
    /// </summary>
    public static ConversionKind Classify(CustomFieldValueType from, CustomFieldValueType to)
    {
        if (from == to)
        {
            return ConversionKind.NoChange;
        }

        return (from, to) switch
        {
            // â”€â”€ Into free text. Every scalar has a canonical string form, and the two text columns
            // differ only in width, so nothing is lost going into the unbounded one.
            (CustomFieldValueType.Text, CustomFieldValueType.LongText) => ConversionKind.Lossless,
            (CustomFieldValueType.Number, CustomFieldValueType.Text) => ConversionKind.Lossless,
            (CustomFieldValueType.Number, CustomFieldValueType.LongText) => ConversionKind.Lossless,
            (CustomFieldValueType.Percent, CustomFieldValueType.Text) => ConversionKind.Lossless,
            (CustomFieldValueType.Rating, CustomFieldValueType.Text) => ConversionKind.Lossless,

            // Bounded target: a stored LongText may exceed ValueText's 4000 characters, and the ones
            // that do cannot be carried across without truncating. Truncation is not offered.
            (CustomFieldValueType.LongText, CustomFieldValueType.Text) => ConversionKind.Lossy,

            // â”€â”€ Out of free text. Parsing can fail per row, which is the definition of lossy here:
            // the rows that parse are converted and the rows that do not are reported, never cleared.
            (CustomFieldValueType.Text, CustomFieldValueType.Number) => ConversionKind.Lossy,

            // â”€â”€ Numeric family, one direction only. Both sit in ValueNumber as a decimal, so the
            // column move is exact and the target applies no constraint the source did not.
            (CustomFieldValueType.Percent, CustomFieldValueType.Number) => ConversionKind.Lossless,
            (CustomFieldValueType.Rating, CustomFieldValueType.Number) => ConversionKind.Lossless,

            // WITHDRAWN, and each for a reason rather than for caution. An adversarial review of the
            // first cut found that all five were classified as convertible while being unable to
            // produce a correct result, which is worse than refusing them:
            //
            //   Number -> Percent, Text -> Percent   Percent means 0..100 and nothing here enforces
            //                                        it. Worse, Number -> Percent was classified
            //                                        Lossless, so RequiresConfirmation returned false
            //                                        and an out-of-range percent would have been
            //                                        written with no warning at all.
            //
            //   Number -> Rating                     Rating is a bounded integer. ToRating checked
            //                                        wholeness and never the bound, so 4000 became a
            //                                        valid rating out of five.
            //
            //   Select <-> MultiSelect               A MultiSelect's selections live in
            //                                        EntityFieldValueOption, and this class is a pure
            //                                        function over ONE EntityFieldValue with no
            //                                        repository -- it cannot create or delete a child
            //                                        row, so Select -> MultiSelect produced a
            //                                        selection-less value and the reverse orphaned the
            //                                        children. Rollback could not undo either, because
            //                                        RestoreOnto writes scalar columns only.
            //
            //   Date <-> DateTime                    DateToDateTime reads ValueDateOnly, but a legacy
            //                                        un-migrated Date row keeps its value in
            //                                        ValueDate with ValueDateOnly null. It would have
            //                                        returned success having converted nothing.
            //
            // Re-admitting any of them requires the missing mechanism first: a range check for the
            // Percent and Rating targets, a repository-aware converter for the choice family, and the
            // move-date-values backfill proven complete for the date family.

            _ => ConversionKind.Impossible,
        };
    }

    /// <summary>True when the caller must explicitly confirm data loss before the job may run.</summary>
    public static bool RequiresConfirmation(CustomFieldValueType from, CustomFieldValueType to) =>
        Classify(from, to) == ConversionKind.Lossy;

    /// <summary>
    /// Converts one row in place, or reports why it cannot.
    ///
    /// <para>
    /// A failed row is left COMPLETELY UNTOUCHED — not cleared, not partially written. The caller
    /// reports it and moves on. Clearing a value the user typed because the target type could not hold
    /// it would be data loss dressed up as a migration, and it is exactly what the rollback exists to
    /// undo, so it must not be caused deliberately.
    /// </para>
    ///
    /// <para>
    /// <paramref name="selectedOptionIds"/> carries the MultiSelect children, which live in their own
    /// table and are therefore invisible to this row alone. No conversion currently on the allowlist
    /// reads it, because the two that did — Select and MultiSelect in both directions — were withdrawn
    /// for exactly that reason: a pure function over one row cannot create or delete a child. The
    /// parameter stays because it is the seam a repository-aware converter needs, and removing it would
    /// mean every caller had to change again when those conversions return.
    /// </para>
    /// </summary>
    public static RowConversionResult Convert(
        EntityFieldValue value,
        CustomFieldValueType from,
        CustomFieldValueType to,
        IReadOnlyList<Guid> selectedOptionIds
    )
    {
        var kind = Classify(from, to);
        if (kind is ConversionKind.Impossible or ConversionKind.NoChange)
        {
            return RowConversionResult.Failed($"No conversion is defined from {from} to {to}.");
        }

        return (from, to) switch
        {
            (CustomFieldValueType.Text, CustomFieldValueType.LongText) => Move(
                value,
                v =>
                {
                    v.ValueLongText = v.ValueText;
                    v.ValueText = null;
                }
            ),

            (CustomFieldValueType.LongText, CustomFieldValueType.Text) => value.ValueLongText
                is { Length: > TextMaxLength }
                ? RowConversionResult.Failed(
                    $"The stored text is {value.ValueLongText.Length} characters, which exceeds "
                        + $"the {TextMaxLength}-character limit of a Text field."
                )
                : Move(
                    value,
                    v =>
                    {
                        v.ValueText = v.ValueLongText;
                        v.ValueLongText = null;
                    }
                ),

            (CustomFieldValueType.Number, CustomFieldValueType.Text) => Move(
                value,
                v =>
                {
                    v.ValueText = Format(v.ValueNumber);
                    v.ValueNumber = null;
                }
            ),

            (CustomFieldValueType.Number, CustomFieldValueType.LongText) => Move(
                value,
                v =>
                {
                    v.ValueLongText = Format(v.ValueNumber);
                    v.ValueNumber = null;
                }
            ),

            (CustomFieldValueType.Percent, CustomFieldValueType.Text) => Move(
                value,
                v =>
                {
                    v.ValueText = Format(v.ValueNumber);
                    v.ValueNumber = null;
                }
            ),

            (CustomFieldValueType.Rating, CustomFieldValueType.Text) => Move(
                value,
                v =>
                {
                    v.ValueText = Format(v.ValueNumber);
                    v.ValueNumber = null;
                }
            ),

            (CustomFieldValueType.Text, CustomFieldValueType.Number) => ParseInto(
                value,
                value.ValueText
            ),

            // Same column, same decimal. Nothing moves; only the declared type changes, which is why
            // these are lossless rather than merely convenient.
            (CustomFieldValueType.Percent, CustomFieldValueType.Number) => RowConversionResult.Ok,
            (CustomFieldValueType.Rating, CustomFieldValueType.Number) => RowConversionResult.Ok,

            // Unreachable: Classify already refused anything not listed above. Guarded so that adding
            // a pair to Classify without adding it here fails loudly instead of silently doing nothing.
            _ => RowConversionResult.Failed(
                $"Conversion from {from} to {to} is classified as {kind} but has no implementation."
            ),
        };
    }

    private static RowConversionResult Move(EntityFieldValue value, Action<EntityFieldValue> move)
    {
        move(value);
        return RowConversionResult.Ok;
    }

    /// <summary>
    /// Invariant culture, deliberately. A decimal written with a comma separator under one server
    /// locale would not parse back under another, and this string is stored data, not display text.
    /// </summary>
    private static string? Format(decimal? number) =>
        number?.ToString(CultureInfo.InvariantCulture);

    private static RowConversionResult ParseInto(EntityFieldValue value, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            // An empty value converts to an empty value. Nothing is lost, so this is not a failure.
            value.ValueNumber = null;
            value.ValueText = null;
            return RowConversionResult.Ok;
        }

        // NOT NumberStyles.Number, which includes AllowThousands. Under that flag "1,5" -- what a
        // European user types meaning one-and-a-half -- parses as the thousands-grouped 15, a silent
        // ten-fold corruption written straight into their record. Caught by test, not by review.
        //
        // AllowExponent is excluded for the same reason in miniature: "1e5" is not something a person
        // typed into a text field meaning 100000, so accepting it would be guessing.
        const NumberStyles Strict =
            NumberStyles.AllowLeadingWhite
            | NumberStyles.AllowTrailingWhite
            | NumberStyles.AllowLeadingSign
            | NumberStyles.AllowDecimalPoint;

        if (!decimal.TryParse(text, Strict, CultureInfo.InvariantCulture, out var parsed))
        {
            return RowConversionResult.Failed($"\"{Truncate(text)}\" is not a number.");
        }

        value.ValueNumber = parsed;
        value.ValueText = null;
        return RowConversionResult.Ok;
    }

    /// <summary>
    /// Keeps a rejected value out of an unbounded log line and out of an error surfaced to a caller.
    /// The point of the message is which row failed and why, not to reproduce its contents.
    /// </summary>
    private static string Truncate(string text) => text.Length <= 40 ? text : text[..40] + "â€¦";
}
