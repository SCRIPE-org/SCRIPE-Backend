using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Compliance;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Compliance;

/// <summary>
/// Verifies CustomFields DSR export isolates values and field labels strictly by tenant boundary
/// even when executed in a background job with no ambient tenant context.
/// </summary>
public sealed class CustomFieldsDsrTenantIsolationTests
{
    [Fact]
    public async Task ExportUserData_ShouldIsolateByTenantId_WhenSameOwnerIdExistsAcrossTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var fieldA = Guid.NewGuid();
        var fieldB = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        using var db = TestSupport.CustomFieldsTestDbContextFactory.Create(
            tenantId: null,
            databaseName: $"cf-dsr-iso-{Guid.NewGuid():N}"
        );

        db.CustomFields.AddRange(
            new CustomField
            {
                Id = fieldA,
                TenantId = tenantA,
                EntityTypeKey = "identity.customer-account",
                Key = "note_a",
                LabelEn = "Tenant A Note",
                LabelAr = "ملاحظة أ",
                ValueType = CustomFieldValueType.LongText,
            },
            new CustomField
            {
                Id = fieldB,
                TenantId = tenantB,
                EntityTypeKey = "identity.customer-account",
                Key = "note_b",
                LabelEn = "Tenant B Secret",
                LabelAr = "سر ب",
                ValueType = CustomFieldValueType.LongText,
            }
        );

        db.EntityFieldValues.AddRange(
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = subjectId,
                FieldDefinitionId = fieldA,
                FieldVersionId = versionId,
                ValueLongText = "tenant-a-value",
            },
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = subjectId,
                FieldDefinitionId = fieldB,
                FieldVersionId = versionId,
                ValueLongText = "tenant-b-secret-value",
            }
        );

        db.CustomFieldValues.AddRange(
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantA,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = subjectId,
                CustomFieldId = fieldA,
                ValueText = "legacy-a",
            },
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantB,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = subjectId,
                CustomFieldId = fieldB,
                ValueText = "legacy-b-secret",
            }
        );

        await db.SaveChangesAsync();

        var provider = new CustomFieldsUserDataProvider(
            db,
            NullLogger<CustomFieldsUserDataProvider>.Instance
        );

        var section = await provider.ExportUserDataAsync(
            subjectId,
            SubjectType.CustomerAccount,
            tenantA
        );
        var json = JsonSerializer.Serialize(section.Data);

        json.Should().Contain("tenant-a-value");
        json.Should().Contain("legacy-a");
        json.Should().Contain("Tenant A Note");
        json.Should().NotContain("tenant-b-secret-value");
        json.Should().NotContain("legacy-b-secret");
        json.Should().NotContain("Tenant B Secret");
    }
}
