using AstraFlow.Assertions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Tests.Persistence;

/// <summary>
/// Direct regression coverage for <see cref="CustomFieldsUnitOfWork.IsUniqueConstraintViolation"/>
/// across provider-specific unique constraint error text and non-EF exceptions.
/// </summary>
public sealed class CustomFieldsUnitOfWorkTests
{
    [Theory]
    [InlineData(
        "SQLite Error 19: 'UNIQUE constraint failed: CustomFields.TenantId, CustomFields.EntityTypeKey, CustomFields.Key'."
    )]
    [InlineData(
        "23505: duplicate key value violates unique constraint \"IX_EntityFieldValues_TenantId_EntityTypeKey_OwnerEntityId_FieldDefinitionId\""
    )]
    [InlineData(
        "Violation of UNIQUE KEY constraint 'IX_EntityFieldValues_TenantId_EntityTypeKey_OwnerEntityId_FieldDefinitionId'. Cannot insert duplicate key in object 'dbo.EntityFieldValues'."
    )]
    [InlineData(
        "ORA-00001: unique constraint (SCHEMA.IX_ENTITYFIELDVALUES_TENANTID_ENTITYTYPEKEY_OWNERENTITYID_FIELDDEFINITIONID) violated"
    )]
    public async Task IsUniqueConstraintViolation_ReturnsTrue_ForProviderUniqueConstraintMessages(
        string providerMessage
    )
    {
        await using var db = CustomFieldsTestDbContextFactory.Create(Guid.NewGuid());
        var uow = new CustomFieldsUnitOfWork(db);
        var exception = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(providerMessage)
        );

        uow.IsUniqueConstraintViolation(exception).Should().BeTrue();
    }

    [Fact]
    public async Task IsUniqueConstraintViolation_ReturnsFalse_ForUnrelatedDbUpdateOrNonEfException()
    {
        await using var db = CustomFieldsTestDbContextFactory.Create(Guid.NewGuid());
        var uow = new CustomFieldsUnitOfWork(db);

        var networkFailure = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(
                "A network-related or instance-specific error occurred while establishing a connection to SQL Server."
            )
        );
        var nonEfException = new InvalidOperationException(
            "UNIQUE constraint failed: duplicate message on non-EF exception"
        );

        uow.IsUniqueConstraintViolation(networkFailure).Should().BeFalse();
        uow.IsUniqueConstraintViolation(nonEfException).Should().BeFalse();
    }
}
