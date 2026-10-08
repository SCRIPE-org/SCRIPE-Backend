using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;

/// <summary>Soft-deletes a non-system answer option scoped to its parent question.</summary>
/// <summary>
/// Represents the DeleteAnswerOptionCommand type.
/// </summary>
public sealed record DeleteAnswerOptionCommand(string QuestionId, string OptionId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["AnswerOption:"];
}
