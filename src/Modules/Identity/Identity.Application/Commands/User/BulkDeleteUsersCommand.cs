using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command payload record used to execute state changes for bulk delete users command.
/// Contains fields such as Search, IsActive.
/// </summary>
public sealed record BulkDeleteUsersCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>;
