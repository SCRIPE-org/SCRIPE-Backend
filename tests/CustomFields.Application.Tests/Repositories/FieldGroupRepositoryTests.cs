using AstraFlow.Assertions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Persistence.Repositories;

namespace CustomFields.Application.Tests.Repositories;

public class FieldGroupRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();

    [Fact]
    public async Task GetByEntityTypeAsync_ReturnsOwnTenantAndGlobalGroups_OrderedBySortOrderThenLabel()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldGroupRepository(context);

        var globalGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
            StableKey = "g1",
            LabelEn = "Compliance",
            SortOrder = 1,
        };
        var ownGroupA = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "g2",
            LabelEn = "Zeta",
            SortOrder = 0,
        };
        var ownGroupB = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "g3",
            LabelEn = "Alpha",
            SortOrder = 0,
        };
        var otherTenantGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = OtherTenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "g4",
            LabelEn = "Hidden",
            SortOrder = 0,
        };
        var otherEntityTypeGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.organization",
            StableKey = "g5",
            LabelEn = "WrongType",
            SortOrder = 0,
        };
        await repo.AddAsync(globalGroup);
        await repo.AddAsync(ownGroupA);
        await repo.AddAsync(ownGroupB);
        await repo.AddAsync(otherTenantGroup);
        await repo.AddAsync(otherEntityTypeGroup);
        await context.SaveChangesAsync();

        var result = await repo.GetByEntityTypeAsync("contacts.person");

        // Own-tenant + global admitted, another tenant's private group and another
        // entity type excluded. SortOrder ascending first (ownGroupA/B share
        // SortOrder=0 and sort by LabelEn next: Alpha before Zeta), globalGroup
        // (SortOrder=1) last.
        result
            .Select(g => g.Id)
            .Should()
            .ContainInOrder(ownGroupB.Id, ownGroupA.Id, globalGroup.Id);
        result.Should().NotContain(g => g.Id == otherTenantGroup.Id);
        result.Should().NotContain(g => g.Id == otherEntityTypeGroup.Id);
    }

    [Fact]
    public async Task GetByEntityTypeAsync_ExcludesSoftDeletedGroups()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldGroupRepository(context);
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "g6",
            LabelEn = "Group",
        };
        await repo.AddAsync(group);
        await context.SaveChangesAsync();

        repo.Delete(group);
        await context.SaveChangesAsync();

        var result = await repo.GetByEntityTypeAsync("contacts.person");

        result.Should().BeEmpty();
    }
}
