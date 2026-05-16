using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

public sealed record BulkUpdateUsersStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : IRequest<Result<int>>;
