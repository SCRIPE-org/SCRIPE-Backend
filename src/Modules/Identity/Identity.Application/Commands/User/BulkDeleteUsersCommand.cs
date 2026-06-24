using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to bulk delete users.
/// </summary>
public sealed record BulkDeleteUsersCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>;
