using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new contactRelationship
/// </summary>
public sealed record CreateContactRelationshipCommand(
    Guid SourceContactId,
    Guid TargetContactId,
    ContactRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRelationships:"];
    public string RestrictableResource => "contact-relationships";
}

/// <summary>
/// Update an existing contactRelationship
/// </summary>
public sealed record UpdateContactRelationshipCommand(
    Guid Id,
    Guid SourceContactId,
    Guid TargetContactId,
    ContactRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRelationships:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "contact-relationships" key. This
    /// request replaces every relationship field, including nullable ValidTo, so any configured
    /// field restriction blocks the whole write.
    /// </summary>
    public string RestrictableResource => "contact-relationships";
}

/// <summary>
/// Delete a contactRelationship (soft delete)
/// </summary>
public sealed record DeleteContactRelationshipCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactRelationships:"];
}
