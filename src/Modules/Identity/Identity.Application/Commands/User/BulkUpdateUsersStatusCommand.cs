using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to bulk update users status.
/// </summary>
public sealed record BulkUpdateUsersStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>;
