using Core.Domain.Abstractions;
using Plugins.Domain.Entities;

namespace Plugins.Application.Tests.Persistence;

public sealed class PluginsAuditRedactionMetadataTests
{
    [Fact]
    public void Plugin_credentials_and_execution_errors_are_redacted_from_audit_payloads()
    {
        AssertRedacted<PluginApiKey>(nameof(PluginApiKey.KeyHash));
        AssertRedacted<PluginApiKey>(nameof(PluginApiKey.KeyPrefix));
        AssertRedacted<PluginExecutionLog>(nameof(PluginExecutionLog.ErrorMessage));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"{typeof(T).Name}.{propertyName}"
        );
    }
}
