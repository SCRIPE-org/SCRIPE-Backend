using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.User;

public sealed record BulkUpdateUsersStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "User";
}
