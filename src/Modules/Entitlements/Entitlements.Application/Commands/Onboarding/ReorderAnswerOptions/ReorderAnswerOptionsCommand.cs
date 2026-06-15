using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Reorders answer options within a question by assigning SortOrder = index based on the ID list.
/// </summary>
public sealed record ReorderAnswerOptionsCommand(
    string QuestionId,
    IReadOnlyList<string> OrderedOptionIds
) : ICommand;
