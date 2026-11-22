using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Tests.Persistence;

public sealed class CustomFieldsAuditRedactionMetadataTests
{
    [Fact]
    public void Encryption_metadata_and_diagnostics_are_redacted_from_audit_payloads()
    {
        AssertRedacted<CustomFieldEncryptionAuditLog>(
            nameof(CustomFieldEncryptionAuditLog.IpAddress)
        );
        AssertRedacted<CustomFieldEncryptionAuditLog>(
            nameof(CustomFieldEncryptionAuditLog.UserAgent)
        );
        AssertRedacted<CustomFieldTenantEncryptionKey>(
            nameof(CustomFieldTenantEncryptionKey.EncryptedTenantSecret)
        );
        AssertRedacted<CustomFieldMigrationSession>(
            nameof(CustomFieldMigrationSession.ErrorMessage)
        );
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
