using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyRelationship
/// </summary>
public sealed record CreatePartyRelationshipCommand(
    Guid SourcePartyId,
    Guid TargetPartyId,
    PartyRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
    public string RestrictableResource => "partyrelationships";
}

/// <summary>
/// Update an existing partyRelationship
/// </summary>
public sealed record UpdatePartyRelationshipCommand(
    Guid Id,
    Guid SourcePartyId,
    Guid TargetPartyId,
    PartyRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyrelationships" key. This
    /// request replaces every relationship field, including nullable ValidTo, so any configured
    /// field restriction blocks the whole write.
    /// </summary>
    public string RestrictableResource => "partyrelationships";
}

/// <summary>
/// Delete a partyRelationship (soft delete)
/// </summary>
public sealed record DeletePartyRelationshipCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRelationships:"];
}
