using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// An immutable snapshot of one <see cref="OptionSet"/>'s item list. What a
/// <see cref="FieldVersion"/> actually binds to.
///
/// <para>
/// <b>Fields bind to a VERSION, never to a set.</b> That is the whole point of this table. A shared
/// set is edited independently of every field using it, so if a field pointed at the set, publishing
/// a new item list would retroactively change what values already stored against the old list mean --
/// with no record that it happened. Pointing at a version keeps stored values permanently
/// interpretable.
/// </para>
///
/// <para>
/// <b>Publishing v2 does not move fields bound to v1.</b> They stay pinned until an admin explicitly
/// rebinds them. Auto-following the newest version would reintroduce exactly the
/// retroactive-meaning-change this design exists to prevent, so it is not offered.
/// </para>
///
/// <para>
/// Reuses <see cref="FieldVersionStatus"/> rather than minting a parallel enum, so this module keeps
/// one version-lifecycle vocabulary instead of two. "Exactly one Published per parent" is enforced
/// procedurally by the publish handler, not by a database constraint -- same as
/// <see cref="FieldVersion"/>.
/// </para>
/// </summary>
public class OptionSetVersion : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Denormalized from the parent OptionSet, same "single-table index seek" reasoning as FieldVersion.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext as OptionSet, so a real FK is legal here.</summary>
    public Guid OptionSetId { get; set; }
    public OptionSet OptionSetNavigation { get; set; } = null!;

    /// <summary>1-based, immutable once Published. Unique per OptionSetId.</summary>
    public int VersionNumber { get; set; }

    /// <summary>See FieldVersionStatus for the transition rule and the "only one Published" invariant.</summary>
    public FieldVersionStatus Status { get; set; } = FieldVersionStatus.Draft;

    public DateTime? PublishedAtUtc { get; set; }
    public Guid? PublishedBy { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see OptionSet.ConcurrencyStamp.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
