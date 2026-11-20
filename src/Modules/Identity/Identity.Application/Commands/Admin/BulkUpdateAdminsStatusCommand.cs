using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command payload record used to execute state changes for bulk updating administrator active status.
/// </summary>
public sealed record BulkUpdateAdminsStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk administrator status updates.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "AccountDossier:", "AuthorizedNavigation:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
