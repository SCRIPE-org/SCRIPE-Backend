using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command payload record used to execute state changes for bulk deleting administrators.
/// </summary>
public sealed record BulkDeleteAdminsCommand(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    IEnumerable<Guid>? Ids = null
) : ICommand<int>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk administrator deletion.</summary>
    public string[] CachePrefixesToInvalidate =>
        [
            "Admin:",
            "AccountDossier:",
            "UserGroup:",
            "AuthorizedNavigation:",
            "Roles:",
            "Permissions:",
        ];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
