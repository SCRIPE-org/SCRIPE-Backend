using Core.Domain.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Tests.Persistence;

public sealed class IntegrationsAuditRedactionMetadataTests
{
    [Fact]
    public void Machine_credential_and_network_scope_values_are_redacted_from_audit_payloads()
    {
        AssertRedacted(nameof(ApiKey.Prefix));
        AssertRedacted(nameof(ApiKey.KeyHash));
        AssertRedacted(nameof(ApiKey.IpWhitelist));
        AssertRedacted(nameof(ApiKey.AllowedOrigins));
    }

    private static void AssertRedacted(string propertyName)
    {
        var property = typeof(ApiKey).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"ApiKey.{propertyName}"
        );
    }
}
