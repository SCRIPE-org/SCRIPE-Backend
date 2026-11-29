using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Reorders answer options within a question by assigning SortOrder = index based on the ID list.
/// </summary>
public sealed record ReorderAnswerOptionsCommand(
    string QuestionId,
    IReadOnlyList<string> OrderedOptionIds
) : ICommand, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
