using Core.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Hubs;

public sealed partial class AuditHub
{
    /// <summary>
    /// Resolves a client-supplied tenant identifier using <see cref="IIdEncryptionService"/>
    /// when available on the active SignalR HTTP context (rejecting raw unencrypted GUIDs in
    /// production HTTP transport), falling back to raw GUID parsing only when invoked in
    /// isolated unit tests without an attached HTTP service provider.
    /// </summary>
    private Guid ParseTenantIdCore(string tenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            throw new HubException("A valid tenant ID is required.");
        }

        var idEncryption = Context
            ?.GetHttpContext()
            ?.RequestServices?.GetService<IIdEncryptionService>();
        if (idEncryption is not null)
        {
            var decrypted = idEncryption.TryDecrypt(tenantId);
            if (decrypted.HasValue && decrypted.Value != Guid.Empty)
            {
                return decrypted.Value;
            }

            throw new HubException("A valid tenant ID is required.");
        }

        if (Guid.TryParse(tenantId, out var parsedTenantId) && parsedTenantId != Guid.Empty)
        {
            return parsedTenantId;
        }

        throw new HubException("A valid tenant ID is required.");
    }
}
