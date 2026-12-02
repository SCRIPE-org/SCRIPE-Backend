namespace Venue.Domain.ConflictEngine;

/// <summary>
/// The set of resources a single allocation request touches.
///
/// Slice B ships leaf resources only (Decision Register, 2026-08-07 changelog entry):
/// <see cref="Entities.ResourceAllocationMode.SingleUnit"/> and
/// <see cref="Entities.ResourceAllocationMode.PooledUnits"/> have real backing entities, but
/// Partitioned/NamedUnits/Composite/AlternativePool (Architecture Map §6.1) do not yet. For a
/// leaf request, <see cref="AffectedResourceIds"/> is always the single <see cref="ResourceId"/>.
///
/// When composite/parent-child support lands, a request against a composite resource will
/// populate <see cref="AffectedResourceIds"/> with every child/ancestor the allocation must
/// also lock and evaluate. <see cref="ConflictEvaluator.Evaluate"/> and
/// <see cref="ConflictEvaluator.DeriveLockOrder"/> already accept that shape, so this type should
/// not need a breaking change to grow into it — only the (separate, future) work of resolving
/// what belongs in the graph.
/// </summary>
public sealed record ResourceGraph
{
    /// <summary>The resource the incoming <see cref="AllocationRequest"/> names directly.</summary>
    public Guid ResourceId { get; }

    /// <summary>
    /// Every resource this request's legality depends on. Leaf-only today: always exactly
    /// <c>[ResourceId]</c>. A future composite graph adds parents/children/dependencies here.
    /// </summary>
    public IReadOnlyList<Guid> AffectedResourceIds { get; }

    /// <summary>
    /// Initializes a <see cref="ResourceGraph"/> for a primary resource and all affected resources.
    /// </summary>
    /// <param name="resourceId">Identifier of the primary requested resource.</param>
    /// <param name="affectedResourceIds">All resource identifiers whose capacity and locks are affected.</param>
    public ResourceGraph(Guid resourceId, IReadOnlyList<Guid> affectedResourceIds)
    {
        ResourceId = resourceId;
        AffectedResourceIds =
            affectedResourceIds ?? throw new ArgumentNullException(nameof(affectedResourceIds));
    }

    /// <summary>Builds the thin pass-through graph for a Slice B leaf resource — no real graph
    /// traversal happens today; this exists so callers and future composite support share one
    /// shape.</summary>
    public static ResourceGraph ForLeaf(Guid resourceId) => new(resourceId, new[] { resourceId });
}
