using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyRole
/// </summary>
public sealed record CreatePartyRoleCommand(
    Guid PartyId,
    PartyRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
    public string RestrictableResource => "partyroles";
}

/// <summary>
/// Update an existing partyRole
/// </summary>
public sealed record UpdatePartyRoleCommand(
    Guid Id,
    Guid PartyId,
    PartyRoleType RoleType,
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
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyroles" key. This full
    /// replacement fails closed if field restrictions are configured for this resource.
    /// </summary>
    public string RestrictableResource => "partyroles";
}

/// <summary>
/// Delete a partyRole (soft delete)
/// </summary>
public sealed record DeletePartyRoleCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyRoles:"];
}
