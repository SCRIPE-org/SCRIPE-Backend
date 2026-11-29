using System.Text.Json;

namespace CustomFields.Application.History;

/// <summary>
/// What actually happened to a definition, as far as the audit trail can honestly say.
///
/// <para>
/// These are DERIVED at read time, not stored. The audit writer only ever emits
/// <c>Create</c>/<c>Update</c>/<c>Delete</c>, and the reason a richer vocabulary is derived here
/// rather than captured at the source is recorded on <see cref="FieldHistoryClassifier"/>.
/// </para>
/// </summary>
public enum FieldHistoryChangeKind
{
    /// <summary>The row was inserted.</summary>
    Created = 0,

    /// <summary>Ordinary property change.</summary>
    Updated = 1,

    /// <summary>
    /// <c>IsActive</c> went true → false. Called out separately because it is the single most
    /// consequential "update" a definition can receive: the field disappears from every form and
    /// stops being written, while every stored value survives untouched.
    /// </summary>
    Deactivated = 2,

    /// <summary><c>IsActive</c> went false → true.</summary>
    Reactivated = 3,

    /// <summary><c>IsDeleted</c> went false → true — a soft delete.</summary>
    Deleted = 4,

    /// <summary><c>IsDeleted</c> went true → false — a restore from the recycle bin.</summary>
    Restored = 5,

    /// <summary>
    /// The row left the database for good. Distinguished from <see cref="Deleted"/> because the two
    /// are not the same event and conflating them makes a retention question unanswerable.
    /// </summary>
    Purged = 6,
}

/// <summary>
/// Turns a raw audit row into the change a human recognises.
///
/// WHY THIS DERIVES INSTEAD OF READING A STORED KIND
/// -------------------------------------------------
/// The writer's vocabulary is three words wide. `AuditableEntityInterceptor` emits
/// <c>Create</c> for an insert, <c>Update</c> for any modification, and <c>Delete</c> only for a
/// HARD delete. Everything else a reader wants to know — was that "update" a soft delete? a
/// restore? a deactivation? — is recoverable from the payload, and is recovered here.
///
/// A SOFT DELETE ARRIVES AS AN UPDATE, AND THAT IS NOT A BUG WE CAN FIX FROM HERE
/// ------------------------------------------------------------------------------
/// `BaseDbContext.SaveChangesAsync` calls `HandleAuditableEntities()` — which flips
/// <c>EntityState.Deleted</c> to <c>Modified</c> — BEFORE `base.SaveChangesAsync()`, and the
/// interceptor fires inside the latter. So by the time the interceptor looks for deleted
/// soft-deletable entries there are none, and its dedicated soft-delete branch never runs. (That
/// branch's own comment asserts the opposite ordering; the comment is wrong.)
///
/// The consequence for any reader is concrete and easy to get wrong: <b>grouping on
/// <c>EventType == "Delete"</c> shows nothing.</b> Soft deletes are <c>Update</c> rows whose
/// payload carries <c>IsDeleted: true</c>.
///
/// This is a Core-owned ordering defect. Repairing it would change the audit event type of every
/// soft delete in every module — dashboards, compliance reports and retention queries all group on
/// <c>EventType</c> — which is not a change a CustomFields feature wave gets to make. So this
/// classifier reads what is actually captured, and is written to stay correct if the defect is ever
/// fixed: a genuine <c>Delete</c> row still maps to <see cref="FieldHistoryChangeKind.Deleted"/>
/// when its payload identifies a soft delete.
///
/// PAYLOAD, NOT PROPERTY-NAME STRING
/// ---------------------------------
/// Classification reads the <c>NewValues</c> JSON rather than splitting the comma-joined
/// <c>ChangedProperties</c> string. The interceptor only puts CHANGED properties into that payload,
/// so a key's presence already proves it changed, and its value says which direction. That removes
/// any dependence on the separator format, and — more importantly — on the payload not having been
/// truncated to <c>ChangedProperties</c>' 1000-character column limit.
/// </summary>
public static class FieldHistoryClassifier
{
    private const string EventCreate = "Create";
    private const string EventUpdate = "Update";
    private const string EventDelete = "Delete";

    /// <summary>
    /// The exact marker `AuditableEntityInterceptor`'s soft-delete branch writes into
    /// <c>OldValues</c>. That branch is currently unreachable (see the type doc), so this is
    /// forward-compatibility rather than live behaviour — matched so that fixing the Core ordering
    /// defect does not turn every soft delete in the history into a
    /// <see cref="FieldHistoryChangeKind.Purged"/>.
    /// </summary>
    private const string SoftDeleteMarker = "Soft Deleted";

    /// <summary>
    /// Definition-level entity types whose audit rows may appear in a field's history.
    ///
    /// <para>
    /// <b>This allowlist is a security boundary, not a convenience filter.</b> Every CustomFields
    /// entity derives from <c>AuditableEntity&lt;Guid&gt;</c>, so the audit table also holds rows
    /// for <c>EntityFieldValue</c>, <c>EntityFieldValueOption</c> and <c>CustomFieldValue</c> —
    /// and those rows' <c>OldValues</c>/<c>NewValues</c> payloads contain <b>the values
    /// themselves</b>. A custom field can hold anything a tenant chooses to put in it, including
    /// personal data about a minor. Widening this list to "all CustomFields entity types" would
    /// turn a definition-history page into a full plaintext value-history export that bypasses
    /// every field-restriction and visibility-rule check on the real value read path.
    /// </para>
    ///
    /// <para>
    /// Add a type here only after confirming its audit payload carries configuration, never
    /// content.
    /// </para>
    /// </summary>
    public static readonly IReadOnlySet<string> AllowedEntityTypes = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        nameof(Domain.Entities.CustomField),
        nameof(Domain.Entities.FieldDefinition),
        nameof(Domain.Entities.FieldVersion),
        nameof(Domain.Entities.FieldOption),
        nameof(Domain.Entities.FieldVisibilityRule),
    };

    /// <summary>
    /// Value-bearing entity types, named explicitly so a test can assert they are absent from
    /// <see cref="AllowedEntityTypes"/>. Listing them beats asserting a count: a count test passes
    /// after someone adds the wrong name and removes a right one.
    /// </summary>
    public static readonly IReadOnlySet<string> ValueBearingEntityTypes = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        nameof(Domain.Entities.EntityFieldValue),
        nameof(Domain.Entities.EntityFieldValueOption),
        nameof(Domain.Entities.CustomFieldValue),
    };

    /// <summary>
    /// The part of a definition an entity type represents, for display.
    ///
    /// <para>
    /// Maps the storage name to the concept an admin recognises, so the history can say "Option"
    /// rather than "FieldOption" and "Field" rather than "CustomField". Unknown types return their
    /// own name rather than a placeholder: showing the raw type is more useful than hiding it, and
    /// this method must never be the reason a row disappears.
    /// </para>
    /// </summary>
    public static string PartFor(string? entityType) =>
        entityType switch
        {
            nameof(Domain.Entities.CustomField) => "Field",
            nameof(Domain.Entities.FieldDefinition) => "Definition",
            nameof(Domain.Entities.FieldVersion) => "Version",
            nameof(Domain.Entities.FieldOption) => "Option",
            nameof(Domain.Entities.FieldVisibilityRule) => "VisibilityRule",
            _ => entityType ?? "Unknown",
        };

    /// <summary>
    /// Classifies one audit row.
    /// </summary>
    /// <param name="eventType">The stored <c>AuditLog.EventType</c>.</param>
    /// <param name="oldValues">The stored <c>OldValues</c> payload, if any.</param>
    /// <param name="newValues">The stored <c>NewValues</c> payload, if any.</param>
    public static FieldHistoryChangeKind Classify(
        string eventType,
        string? oldValues,
        string? newValues
    )
    {
        if (string.Equals(eventType, EventCreate, StringComparison.Ordinal))
        {
            return FieldHistoryChangeKind.Created;
        }

        if (string.Equals(eventType, EventDelete, StringComparison.Ordinal))
        {
            // Only reachable for a hard delete today. The marker check keeps this correct if the
            // Core ordering defect is fixed and real soft deletes start arriving as Delete rows.
            return string.Equals(oldValues, SoftDeleteMarker, StringComparison.Ordinal)
                ? FieldHistoryChangeKind.Deleted
                : FieldHistoryChangeKind.Purged;
        }

        if (!string.Equals(eventType, EventUpdate, StringComparison.Ordinal))
        {
            // Not a shape this surface queries for. Reported as a plain change rather than
            // discarded, so an unexpected event type is visible in the history instead of silently
            // shrinking it -- a history that quietly drops rows is worse than one showing a vague
            // one.
            return FieldHistoryChangeKind.Updated;
        }

        var changed = ReadChangedFlags(newValues);

        // Deletion outranks deactivation: one SaveChanges can flip both (the delete handler sets
        // IsActive = false alongside IsDeleted on some paths), and "Deleted" is the event that
        // actually describes what happened.
        if (changed.IsDeleted is bool deleted)
        {
            return deleted ? FieldHistoryChangeKind.Deleted : FieldHistoryChangeKind.Restored;
        }

        if (changed.IsActive is bool active)
        {
            return active ? FieldHistoryChangeKind.Reactivated : FieldHistoryChangeKind.Deactivated;
        }

        return FieldHistoryChangeKind.Updated;
    }

    /// <summary>
    /// Splits the comma-joined <c>ChangedProperties</c> column into names.
    ///
    /// <para>
    /// Used for DISPLAY only — classification never depends on it (see the type doc). Blank entries
    /// are dropped so a trailing separator cannot produce an empty chip in the UI.
    /// </para>
    /// </summary>
    public static IReadOnlyList<string> ParseChangedProperties(string? changedProperties)
    {
        if (string.IsNullOrWhiteSpace(changedProperties))
        {
            return Array.Empty<string>();
        }

        return changedProperties
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToArray();
    }

    private readonly record struct ChangedFlags(bool? IsDeleted, bool? IsActive);

    /// <summary>
    /// Pulls the two lifecycle booleans out of a <c>NewValues</c> payload.
    ///
    /// <para>
    /// Returns nulls rather than throwing on anything unparseable. The writer itself falls back to
    /// the literal string <c>"{}"</c> when serialization fails, so a malformed payload is a shape
    /// this reader must expect — and a history page that 500s because one historical row is
    /// unparseable is strictly worse than one that reports that row as a plain change.
    /// </para>
    /// </summary>
    private static ChangedFlags ReadChangedFlags(string? newValues)
    {
        if (string.IsNullOrWhiteSpace(newValues))
        {
            return new ChangedFlags(null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(newValues);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new ChangedFlags(null, null);
            }

            return new ChangedFlags(
                ReadBool(document.RootElement, nameof(Domain.Entities.CustomField.IsDeleted)),
                ReadBool(document.RootElement, nameof(Domain.Entities.CustomField.IsActive))
            );
        }
        catch (JsonException)
        {
            return new ChangedFlags(null, null);
        }
    }

    private static bool? ReadBool(JsonElement root, string propertyName)
    {
        // Case-sensitive on purpose: the property names come from EF's model metadata, so they
        // match the CLR property names exactly. A case-insensitive lookup would only ever hide a
        // rename.
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            // Some providers round-trip a bool column as 0/1; tolerate it rather than mis-report
            // the change as an ordinary update.
            JsonValueKind.Number when value.TryGetInt32(out var number) => number != 0,
            _ => null,
        };
    }
}
