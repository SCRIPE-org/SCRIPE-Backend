using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.User;

public sealed record BulkDeleteUsersCommand(
    IEnumerable<Guid>? Ids,
    string? Search = null,
    bool? IsActive = null
) : ICommand<int>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Delete;
    public string AuditEntityType => "User";
}
