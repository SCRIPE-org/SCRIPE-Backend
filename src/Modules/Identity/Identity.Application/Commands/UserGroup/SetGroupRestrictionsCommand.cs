using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Set restrictions for a user group (nuke-and-pave).
/// </summary>
public sealed record SetGroupRestrictionsCommand(
    string GroupId,
    IReadOnlyList<GroupRestrictionInput> Restrictions
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when group restrictions are replaced.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "Admin:", "Permissions:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.UserGroups.Restrictions.Enabled";
}
