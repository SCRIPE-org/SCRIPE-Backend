using AstraFlow.Assertions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence.Repositories;

namespace CustomFields.Application.Tests.Repositories;

public class CustomFieldRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task KeyExistsAsync_SoftDeletedRow_StillCountsAsExisting()
    {
        // Regression test: the DB unique index on (TenantId, EntityTypeKey, Key)
        // (CustomFieldConfiguration) has no HasFilter, so it still enforces
        // uniqueness against soft-deleted rows. KeyExistsAsync must therefore also
        // count a soft-deleted row as "exists" -- returning false here would let
        // CreateCustomFieldCommandHandler's pre-check pass for a key that then
        // collides at SaveChanges.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new CustomFieldRepository(context);
        var field = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
            ValueType = CustomFieldValueType.Text,
        };
        await repo.AddAsync(field);
        await context.SaveChangesAsync();

        repo.Delete(field);
        await context.SaveChangesAsync();

        (await repo.KeyExistsAsync("contacts.person", "shirt_size")).Should().BeTrue();
    }

    [Fact]
    public async Task KeyExistsAsync_NoMatchingRow_ReturnsFalse()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new CustomFieldRepository(context);

        (await repo.KeyExistsAsync("contacts.person", "no_such_key")).Should().BeFalse();
    }

    [Fact]
    public async Task KeyExistsAsync_ExcludeId_SkipsTheExcludedRow()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new CustomFieldRepository(context);
        var field = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
            ValueType = CustomFieldValueType.Text,
        };
        await repo.AddAsync(field);
        await context.SaveChangesAsync();

        (await repo.KeyExistsAsync("contacts.person", "shirt_size", excludeId: field.Id))
            .Should()
            .BeFalse();
        (await repo.KeyExistsAsync("contacts.person", "shirt_size")).Should().BeTrue();
    }
}
