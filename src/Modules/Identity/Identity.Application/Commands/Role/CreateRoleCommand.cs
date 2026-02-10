using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command
/// </summary>
public sealed record CreateRoleCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    int Priority = 0
) : ICommand<string>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "Role";
}
