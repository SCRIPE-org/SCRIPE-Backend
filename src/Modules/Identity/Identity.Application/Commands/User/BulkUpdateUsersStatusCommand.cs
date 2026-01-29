using Core.Application.Common;
using Core.Application.Messaging;

namespace Identity.Application.Commands.User;

public sealed record BulkUpdateUsersStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>;
