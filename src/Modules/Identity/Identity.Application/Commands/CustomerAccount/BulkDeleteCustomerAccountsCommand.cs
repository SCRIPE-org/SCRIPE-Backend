using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Command payload record used to execute state changes for bulk deleting customer accounts.
/// </summary>
public sealed record BulkDeleteCustomerAccountsCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk customer account deletion.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:"];
}
