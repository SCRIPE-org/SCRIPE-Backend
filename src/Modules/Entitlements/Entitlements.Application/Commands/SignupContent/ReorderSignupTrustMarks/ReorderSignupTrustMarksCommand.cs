using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupTrustMarks;

/// <summary>
/// Reorders trust marks by assigning SortOrder = index based on the provided ID list.
/// </summary>
public sealed record ReorderSignupTrustMarksCommand(
    IReadOnlyList<string> OrderedIds
) : ICommand;
