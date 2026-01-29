using Core.Application.Common;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

public sealed record BulkDeleteAdminsCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>;
