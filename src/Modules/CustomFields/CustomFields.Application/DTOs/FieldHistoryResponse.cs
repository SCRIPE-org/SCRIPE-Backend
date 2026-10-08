using CustomFields.Application.History;

namespace CustomFields.Application.DTOs;

/// <summary>
/// One page of a custom-field definition's change history (Wave 6 row 6.6).
/// </summary>
/// <param name="Items">The page's entries, newest first.</param>
/// <param name="TotalCount">Total matching entries across all pages.</param>
/// <param name="Page">1-based page number echoed back.</param>
/// <param name="PageSize">Page size echoed back.</param>
///
/// <remarks>
/// There is deliberately NO "history may be incomplete" flag here. The two reasons a history could
/// be incomplete are handled elsewhere or not at all, and a nullable field nobody writes is worse
/// than no field:
/// <list type="bullet">
/// <item>
/// A deployment with no audit store reachable returns a FAILURE, not a qualified success â€” an empty
/// 200 would say "nothing changed" when the truth is "nothing was recorded".
/// </item>
/// <item>
/// Audit retention/archival does age rows out, but this module has no honest source for that
/// window today. Adding the field before the window can be quoted would ship exactly the kind of
/// written-but-never-read column Wave 6 already catalogued four of.
/// </item>
/// </list>
/// </remarks>
/// <summary>
/// Represents the FieldHistoryResponse type.
/// </summary>
public sealed record FieldHistoryResponse(
    IReadOnlyList<FieldHistoryEntryResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);

/// <summary>
/// A single change to a custom-field definition or one of its parts.
/// </summary>
/// <param name="Id">
/// The audit entry's own id, encrypted. Carried so a caller can quote a specific entry when raising
/// a question about it; it is not a link to anything in this module.
/// </param>
/// <param name="Timestamp">When the change was committed (UTC).</param>
/// <param name="ChangeKind">
/// What happened, derived from the payload â€” see <see cref="FieldHistoryChangeKind"/> for why this
/// is derived rather than read from a stored column. Serialized as its name, not its number.
/// </param>
/// <param name="Part">
/// Which part of the definition changed: the field itself, its published definition twin, a
/// version, an option, or a visibility rule. Lets a reader tell "the label was renamed" from "an
/// option was removed" without reading the property list.
/// </param>
/// <param name="ChangedProperties">
/// Names of the properties that changed. Empty for a create (where everything is new) and for a
/// purge (where nothing survives to compare).
/// </param>
/// <param name="PerformedBy">
/// Username of whoever made the change, as recorded at the time. Deliberately the stored string
/// rather than a live lookup: a history must show who it WAS, and renaming or deleting the account
/// afterwards must not rewrite the past.
/// </param>
/// <param name="PerformedById">The actor's id, encrypted. Null for system-initiated changes.</param>
/// <param name="CorrelationId">
/// Request-trace id, when one was captured. Groups the several rows one API call produces â€” a
/// single field update writes to CustomField, FieldDefinition and FieldVersion â€” so a reader can
/// see them as one action rather than three.
/// </param>
/// <summary>
/// Represents the FieldHistoryEntryResponse type.
/// </summary>
public sealed record FieldHistoryEntryResponse(
    string Id,
    DateTime Timestamp,
    string ChangeKind,
    string Part,
    IReadOnlyList<string> ChangedProperties,
    string? PerformedBy,
    string? PerformedById,
    string? CorrelationId
);
