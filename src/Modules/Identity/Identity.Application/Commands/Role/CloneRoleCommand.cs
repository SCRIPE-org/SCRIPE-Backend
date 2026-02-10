using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Clone an existing role with its permissions.
/// Only copies permissions that the cloner also has (intersection filtering).
/// </summary>
public sealed record CloneRoleCommand(
    /// <summary>Source role ID to clone from.</summary>
    Guid SourceRoleId,
    /// <summary>New role names.</summary>
    string NameEn,
    string NameAr,
    /// <summary>Optional description override.</summary>
    string? DescriptionEn,
    string? DescriptionAr
) : ICommand<Guid>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "Role";
}
