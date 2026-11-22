using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer admin to another tenant command.
/// </summary>
public sealed record TransferAdminCommand(
    string AdminId,
    string? TargetTenantId,
    string TargetRoleId
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator is transferred across tenants.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "AccountDossier:", "Tenant:", "Roles:", "UserGroup:", "AuthorizedNavigation:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Admins.Transfer.Enabled";
}
