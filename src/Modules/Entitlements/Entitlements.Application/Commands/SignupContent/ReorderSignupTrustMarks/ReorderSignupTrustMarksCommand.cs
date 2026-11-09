using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupTrustMarks;

/// <summary>
/// Reorders trust marks by assigning SortOrder = index based on the provided ID list.
/// </summary>
public sealed record ReorderSignupTrustMarksCommand(IReadOnlyList<string> OrderedIds)
    : ICommand,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
