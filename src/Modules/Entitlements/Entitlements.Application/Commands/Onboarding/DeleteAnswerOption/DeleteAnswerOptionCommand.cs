using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;

/// <summary>Soft-deletes a non-system answer option scoped to its parent question.</summary>
/// <summary>
/// Represents the DeleteAnswerOptionCommand type.
/// </summary>
public sealed record DeleteAnswerOptionCommand(string QuestionId, string OptionId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["AnswerOption:"];
}
