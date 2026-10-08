using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// The prior state of one <see cref="EntityFieldValue"/>, captured immediately before a destructive
/// job changed it, so that job can be rolled back (P-9).
///
/// <para>
/// <b>This table is write-and-consume, never read by a user.</b> There is no query handler, no
/// controller, and no endpoint of any kind, and that is a deliberate constraint rather than an
/// unfinished edge. It holds the plaintext prior contents of arbitrary custom fields across
/// potentially every tenant â€” a medical note, a national id, a safeguarding record. A read API over
/// that would be a data-exfiltration surface with no legitimate consumer, since the only thing that
/// ever needs these rows is the rollback that runs inside the same job. Rollback consumes them
/// in-process. Nothing renders them.
/// </para>
///
/// <para>
/// <b>It deliberately does NOT derive from <c>AuditableEntity</c>, and that is a security boundary
/// rather than a style choice.</b> <c>AuditableEntity</c> implements <c>IAuditable</c>;
/// <c>AuditableEntityInterceptor</c> selects <c>Entries&lt;IAuditable&gt;()</c> and, on insert,
/// serializes EVERY <c>CurrentValues</c> property into <c>AuditLog.NewValues</c> â€” which would include
/// <see cref="PriorStateJson"/> verbatim. That audit row lands in the Identity database, is retained
/// far longer than this table's window, is readable by anyone holding <c>audit.view</c>, and is
/// reached by no anonymizer. One inheritance edge would therefore have copied the plaintext prior
/// values of every tenant into a long-lived readable table, defeating the short window, the
/// SuperAdmin-only access, the never-rendered rule and the absence of a read endpoint all at once.
///
/// <c>Entity&lt;Guid&gt;</c> keeps <c>ISoftDeletable</c>, which the purge job needs, and drops
/// <c>IAuditable</c>, which is the leak. The cost is that this table carries no CreatedAt/CreatedBy â€”
/// acceptable, because <see cref="CapturedAtUtc"/> and <see cref="JobRunId"/> already record when a row
/// was written and by which run, and no further audit question can be asked of a row nobody may read.
/// </para>
///
/// <para>
/// <b>Retention is short and enforced by a purge job</b>, not by anything asking politely.
/// <see cref="ExpiresAtUtc"/> is stamped at capture and a background job deletes past it. A snapshot
/// that outlives its rollback window is pure liability: it can no longer be used for anything, and it
/// is still a copy of somebody's data.
/// </para>
/// </summary>
// NOT AuditableEntity. See the class remarks for why this single inheritance edge would have
// defeated every constraint this table exists to enforce.
/// <summary>
/// Represents the FieldValueSnapshot type.
/// </summary>
public class FieldValueSnapshot : Entity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Copied from the value being snapshotted, so a row carries the tenant whose data it holds.
    ///
    /// <para>
    /// <b>The ambient tenant filter does NOT protect the rollback read, and must not be relied on
    /// for it.</b> A migration job runs with no tenant context, so <c>CurrentTenantId</c> is null and
    /// the ambient filter would admit only null-tenant rows â€” a rollback reading through the filter
    /// would silently restore nothing for every real tenant. The rollback therefore reads with
    /// <c>IgnoreQueryFilters</c> on purpose, exactly as the DSR provider does and for the same
    /// reason. What makes that safe here is not the filter: it is that no caller-facing path can
    /// reach these rows at all.
    /// </para>
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Groups every snapshot taken by ONE job run. This is the rollback key: "undo run X" is a single
    /// indexed read on this column, and a rollback can never partially match a different run's rows.
    /// </summary>
    public Guid JobRunId { get; set; }

    /// <summary>The <see cref="EntityFieldValue"/> row this is a snapshot of.</summary>
    public Guid EntityFieldValueId { get; set; }

    /// <summary>
    /// The field whose type change caused the capture. Not a foreign key: a rollback may need to run
    /// after the definition itself was removed, and a real FK would either block that deletion or
    /// cascade the snapshots away exactly when they are needed.
    /// </summary>
    public Guid FieldDefinitionId { get; set; }

    /// <summary>
    /// The whole prior row, serialized â€” every value column plus the ids of any
    /// <c>EntityFieldValueOption</c> children.
    ///
    /// <para>
    /// <b>Why JSON rather than mirrored columns.</b> <see cref="EntityFieldValue"/> already carries
    /// nine value columns, and <c>ValueColumns</c>'s own documentation forecasts more with each wave â€”
    /// a media reference for File/Image, a target pair for EntityReference. A mirrored snapshot table
    /// would have to be migrated on all three providers every time one is added, and the failure mode
    /// of forgetting is silent: the rollback restores everything except the new column. JSON absorbs a
    /// new column with no migration, and nothing queries inside this text, because nothing reads this
    /// table except the rollback that wrote it.
    /// </para>
    ///
    /// <para>
    /// The MultiSelect child rows are included for the same reason they matter: changing a field away
    /// from MultiSelect deletes them, and a rollback that restored only the parent would leave a
    /// MultiSelect value that has lost every selection.
    /// </para>
    /// </summary>
    public string PriorStateJson { get; set; } = null!;

    /// <summary>When the snapshot was taken.</summary>
    public DateTime CapturedAtUtc { get; set; }

    /// <summary>
    /// When the purge job may delete this row. Stamped at capture from the configured window rather
    /// than computed at purge time, so shortening the window later cannot retroactively strand rows
    /// that a running rollback still expects to find.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }
}
