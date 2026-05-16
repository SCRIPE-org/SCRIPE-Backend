using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

public sealed record BulkDeleteUsersCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<int>>;
