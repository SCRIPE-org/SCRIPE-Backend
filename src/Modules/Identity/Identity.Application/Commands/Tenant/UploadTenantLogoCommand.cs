using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using MediatR;

namespace Identity.Application.Commands.Tenant;

public record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : IRequest<Result<string>>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Tenant";
    public string? AuditEntityId => TenantId;
}
