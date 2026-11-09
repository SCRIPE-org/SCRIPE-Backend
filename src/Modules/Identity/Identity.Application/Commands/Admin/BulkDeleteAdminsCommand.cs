using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command payload record used to execute state changes for bulk delete admins command.
/// Contains fields such as TenantId, Search, IsActive, RequiredFeatureName.
/// </summary>
public sealed record BulkDeleteAdminsCommand(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    IEnumerable<Guid>? Ids = null
) : ICommand<int>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
