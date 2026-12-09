using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;

namespace Identity.Infrastructure.Services;

public sealed partial class AuthOriginPolicyEvaluator
{
    private async Task<Error> RejectAndAuditAsync(
        string operation,
        string requestOrigin,
        Guid? principalTenantId,
        string code,
        string message,
        CancellationToken ct
    )
    {
        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.AccessDenied,
                JsonSerializer.Serialize(
                    new
                    {
                        Event = "CrossOriginAuthenticationRejected",
                        Operation = operation,
                        RequestOrigin = requestOrigin,
                        PrincipalTenantId = principalTenantId,
                        Code = code,
                    }
                ),
                ct
            );
        }

        return Error.Forbidden(code, message);
    }
}
