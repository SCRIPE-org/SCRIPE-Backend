using Core.Application.Common;
using Core.Application.Messaging;

namespace Identity.Application.Commands.User;

public sealed record BulkDeleteUsersCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>;
