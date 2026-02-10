using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

public sealed record BulkDeleteAdminsCommand(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    IEnumerable<Guid>? Ids = null
) : ICommand<int>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.BulkAdminDelete;
    public string AuditEntityType => "Admin";
}
