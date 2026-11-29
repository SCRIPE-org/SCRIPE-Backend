using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;

/// <summary>
/// Reorders customer logos by assigning SortOrder = index based on the provided ID list.
/// </summary>
public sealed record ReorderSignupCustomerLogosCommand(IReadOnlyList<string> OrderedIds)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
