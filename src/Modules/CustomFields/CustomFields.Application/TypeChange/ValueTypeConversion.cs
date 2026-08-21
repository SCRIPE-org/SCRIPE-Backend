using System.Globalization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.TypeChange;

/// <summary>How a conversion between two value types behaves before any row is touched.</summary>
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
            // ── Into free text. Every scalar has a canonical string form, and the two text columns
            // differ only in width, so nothing is lost going into the unbounded one.
            (CustomFieldValueType.Text, CustomFieldValueType.LongText) => ConversionKind.Lossless,
            (CustomFieldValueType.Number, CustomFieldValueType.Text) => ConversionKind.Lossless,
            (CustomFieldValueType.Number, CustomFieldValueType.LongText) => ConversionKind.Lossless,
            (CustomFieldValueType.Percent, CustomFieldValueType.Text) => ConversionKind.Lossless,
            (CustomFieldValueType.Rating, CustomFieldValueType.Text) => ConversionKind.Lossless,

            // Bounded target: a stored LongText may exceed ValueText's 4000 characters, and the ones
            // that do cannot be carried across without truncating. Truncation is not offered.
            (CustomFieldValueType.LongText, CustomFieldValueType.Text) => ConversionKind.Lossy,

            // ── Out of free text. Parsing can fail per row, which is the definition of lossy here:
            // the rows that parse are converted and the rows that do not are reported, never cleared.
            (CustomFieldValueType.Text, CustomFieldValueType.Number) => ConversionKind.Lossy,
            (CustomFieldValueType.Text, CustomFieldValueType.Percent) => ConversionKind.Lossy,

            // ── Numeric family. Both sit in ValueNumber as a decimal, so the column move is exact;
            // what differs is the constraint the target type applies.
            (CustomFieldValueType.Number, CustomFieldValueType.Percent) => ConversionKind.Lossless,
            (CustomFieldValueType.Percent, CustomFieldValueType.Number) => ConversionKind.Lossless,

            // Rating is a bounded integer, so an arbitrary decimal may not fit.
            (CustomFieldValueType.Number, CustomFieldValueType.Rating) => ConversionKind.Lossy,
            (CustomFieldValueType.Rating, CustomFieldValueType.Number) => ConversionKind.Lossless,

            // ── Date family. A calendar date becomes midnight UTC exactly; the reverse discards a
            // time of day that was really stored, which is a loss even when the time is midnight,
            // because the two cases are indistinguishable afterwards.
            (CustomFieldValueType.Date, CustomFieldValueType.DateTime) => ConversionKind.Lossless,
            (CustomFieldValueType.DateTime, CustomFieldValueType.Date) => ConversionKind.Lossy,

            // ── Choice family. One selection is a valid multi-selection; several selections are not
            // a valid single one.
            (CustomFieldValueType.Select, CustomFieldValueType.MultiSelect) => ConversionKind.Lossless,
            (CustomFieldValueType.MultiSelect, CustomFieldValueType.Select) => ConversionKind.Lossy,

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
    /// table and are therefore invisible to this row alone.
    /// </para>
    /// </summary>
    public static RowConversionResult Convert(
        EntityFieldValue value,
        CustomFieldValueType from,
        CustomFieldValueType to,
        IReadOnlyList<Guid> selectedOptionIds)
    {
        var kind = Classify(from, to);
        if (kind is ConversionKind.Impossible or ConversionKind.NoChange)
        {
            return RowConversionResult.Failed(
                $"No conversion is defined from {from} to {to}.");
        }

        return (from, to) switch
        {
            (CustomFieldValueType.Text, CustomFieldValueType.LongText) =>
                Move(value, v => { v.ValueLongText = v.ValueText; v.ValueText = null; }),

            (CustomFieldValueType.LongText, CustomFieldValueType.Text) =>
                value.ValueLongText is { Length: > TextMaxLength }
                    ? RowConversionResult.Failed(
                        $"The stored text is {value.ValueLongText.Length} characters, which exceeds "
                        + $"the {TextMaxLength}-character limit of a Text field.")
                    : Move(value, v => { v.ValueText = v.ValueLongText; v.ValueLongText = null; }),

            (CustomFieldValueType.Number, CustomFieldValueType.Text) =>
                Move(value, v => { v.ValueText = Format(v.ValueNumber); v.ValueNumber = null; }),

            (CustomFieldValueType.Number, CustomFieldValueType.LongText) =>
                Move(value, v => { v.ValueLongText = Format(v.ValueNumber); v.ValueNumber = null; }),

            (CustomFieldValueType.Percent, CustomFieldValueType.Text) =>
                Move(value, v => { v.ValueText = Format(v.ValueNumber); v.ValueNumber = null; }),

            (CustomFieldValueType.Rating, CustomFieldValueType.Text) =>
                Move(value, v => { v.ValueText = Format(v.ValueNumber); v.ValueNumber = null; }),

            (CustomFieldValueType.Text, CustomFieldValueType.Number) => ParseInto(value, value.ValueText),
            (CustomFieldValueType.Text, CustomFieldValueType.Percent) => ParseInto(value, value.ValueText),

            // Same column, same decimal. Nothing moves; only the declared type changes, which is why
            // these are lossless rather than merely convenient.
            (CustomFieldValueType.Number, CustomFieldValueType.Percent) => RowConversionResult.Ok,
            (CustomFieldValueType.Percent, CustomFieldValueType.Number) => RowConversionResult.Ok,
            (CustomFieldValueType.Rating, CustomFieldValueType.Number) => RowConversionResult.Ok,

            (CustomFieldValueType.Number, CustomFieldValueType.Rating) => ToRating(value),

            (CustomFieldValueType.Date, CustomFieldValueType.DateTime) => DateToDateTime(value),
            (CustomFieldValueType.DateTime, CustomFieldValueType.Date) => DateTimeToDate(value),

            (CustomFieldValueType.Select, CustomFieldValueType.MultiSelect) => RowConversionResult.Ok,
            (CustomFieldValueType.MultiSelect, CustomFieldValueType.Select) =>
                MultiToSingle(value, selectedOptionIds),

            // Unreachable: Classify already refused anything not listed above. Guarded so that adding
            // a pair to Classify without adding it here fails loudly instead of silently doing nothing.
            _ => RowConversionResult.Failed(
                $"Conversion from {from} to {to} is classified as {kind} but has no implementation."),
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

    private static RowConversionResult ToRating(EntityFieldValue value)
    {
        if (value.ValueNumber is null)
        {
            return RowConversionResult.Ok;
        }

        var number = value.ValueNumber.Value;
        if (number != decimal.Truncate(number))
        {
            return RowConversionResult.Failed(
                $"{Format(number)} is not a whole number, and a rating must be.");
        }

        return RowConversionResult.Ok;
    }

    private static RowConversionResult DateToDateTime(EntityFieldValue value)
    {
        if (value.ValueDateOnly is null)
        {
            return RowConversionResult.Ok;
        }

        // Midnight UTC, and the timezone is stamped explicitly rather than left null: a DateTime value
        // with no timezone is ambiguous, and the whole point of DateTime in this module is that it
        // carries one.
        value.ValueDate = value.ValueDateOnly.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        value.ValueTimeZoneId = "UTC";
        value.ValueDateOnly = null;
        return RowConversionResult.Ok;
    }

    private static RowConversionResult DateTimeToDate(EntityFieldValue value)
    {
        if (value.ValueDate is null)
        {
            return RowConversionResult.Ok;
        }

        var instant = value.ValueDate.Value;
        if (instant.TimeOfDay != TimeSpan.Zero)
        {
            return RowConversionResult.Failed(
                $"The stored instant has a time of day ({instant.TimeOfDay}), which a Date field "
                + "cannot hold.");
        }

        value.ValueDateOnly = DateOnly.FromDateTime(instant);
        value.ValueDate = null;
        value.ValueTimeZoneId = null;
        return RowConversionResult.Ok;
    }

    private static RowConversionResult MultiToSingle(
        EntityFieldValue value, IReadOnlyList<Guid> selectedOptionIds)
    {
        if (selectedOptionIds.Count == 0)
        {
            return RowConversionResult.Ok;
        }

        if (selectedOptionIds.Count > 1)
        {
            return RowConversionResult.Failed(
                $"{selectedOptionIds.Count} options are selected, and a Select field holds one. "
                + "Reduce the selection on this record before converting the field.");
        }

        value.ValueOptionId = selectedOptionIds[0];
        return RowConversionResult.Ok;
    }

    /// <summary>
    /// Keeps a rejected value out of an unbounded log line and out of an error surfaced to a caller.
    /// The point of the message is which row failed and why, not to reproduce its contents.
    /// </summary>
    private static string Truncate(string text) =>
        text.Length <= 40 ? text : text[..40] + "…";
}
