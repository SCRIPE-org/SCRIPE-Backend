using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using CustomFields.Domain.Enums;
using Core.Application.Idempotency;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Changes a custom field's value type, converting every stored value (Wave 6 row 6.2).
///
/// <para>
/// <b>Two-phase, and it refuses rather than partially converting.</b> The job first walks every value
/// WITHOUT writing anything. If a single row cannot convert, the whole change is refused and the rows
/// that would have failed are named. Only a completely clean dry run proceeds to write.
/// </para>
///
/// <para>
/// That is not caution for its own sake — a partial conversion produces a genuinely corrupt field. A
/// Text-to-Number change where three values do not parse would leave those three holding
/// <c>ValueText</c> while the field declares itself Number, so every read path looks in
/// <c>ValueNumber</c>, finds nothing, and shows those records as empty. The data is still there and is
/// invisible, which is worse than either converting it or refusing.
/// </para>
/// </summary>
/// <param name="FieldId">The field definition to change.</param>
/// <param name="TargetType">The type to change it to.</param>
/// <param name="ConfirmDataLoss">
/// Required for a conversion <see cref="ValueTypeConversion.Classify"/> calls Lossy. Never accepted
/// for an Impossible one — those are refused outright, with no flag that overrides them.
/// </param>
/// <summary>
/// Represents the ChangeFieldTypeCommand type.
/// </summary>
public sealed record ChangeFieldTypeCommand(
    string FieldId,
    CustomFieldValueType TargetType,
    bool ConfirmDataLoss = false)
    : ICommand<ChangeFieldTypeResult>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>One value that could not be converted, and why.</summary>
/// <param name="EntityFieldValueId">The value row.</param>
/// <param name="OwnerEntityId">
/// The record holding it — the only identifier an admin can actually act on, since they cannot look
/// up a value row but they can open the person or the booking it belongs to.
/// </param>
/// <param name="Reason">Why this row cannot convert, in words an admin can act on.</param>
/// <summary>
/// Represents the ConversionRefusal type.
/// </summary>
public sealed record ConversionRefusal(Guid EntityFieldValueId, Guid OwnerEntityId, string Reason);

/// <summary>
/// The outcome of a type-change attempt.
/// </summary>
/// <param name="JobRunId">
/// The rollback handle. Non-empty only when values were actually written — a refused dry run has
/// nothing to roll back, and returning an id for it would invite an admin to "undo" a change that
/// never happened.
/// </param>
/// <param name="Kind">How the conversion was classified before it ran.</param>
/// <param name="Examined">How many values were walked.</param>
/// <param name="Converted">How many were written. Zero on a refused dry run.</param>
/// <param name="Refusals">
/// Every row that could not convert. Capped for transport — see <see cref="MaxReportedRefusals"/> —
/// with <paramref name="TotalRefusals"/> carrying the true count.
/// </param>
/// <param name="TotalRefusals">The real number of failures, whether or not all are listed.</param>
/// <param name="Applied">
/// False when the change was refused. Distinguished from <c>Converted == 0</c> because a field with no
/// values at all converts successfully and legitimately writes nothing.
/// </param>
/// <summary>
/// Represents the ChangeFieldTypeResult type.
/// </summary>
public sealed record ChangeFieldTypeResult(
    Guid JobRunId,
    ConversionKind Kind,
    int Examined,
    int Converted,
    IReadOnlyList<ConversionRefusal> Refusals,
    int TotalRefusals,
    bool Applied)
{
    /// <summary>
    /// A refusal list is a diagnostic, not a data export. An admin fixing a hundred records works from
    /// the first handful and re-runs; serialising fifty thousand rows into an HTTP response to prove
    /// thoroughness would be a denial-of-service against the caller.
    /// </summary>
    public const int MaxReportedRefusals = 100;
}
