using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Clone an existing role with its permissions.
/// Only copies permissions that the cloner also has (intersection filtering).
/// </summary>
/// <param name="SourceRoleId">Source role ID to clone from.</param>
/// <param name="NameEn">New role English name.</param>
/// <param name="NameAr">New role Arabic name.</param>
/// <param name="DescriptionEn">Optional English description override.</param>
/// <param name="DescriptionAr">Optional Arabic description override.</param>
public sealed record CloneRoleCommand(
    Guid SourceRoleId,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr
) : ICommand<Guid>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a role is cloned.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "Permissions:", "AuthorizedNavigation:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Roles.Clone.Enabled";
}
