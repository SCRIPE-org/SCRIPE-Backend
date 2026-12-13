using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Services;

namespace OrganizationCore.Application.Tests.Services;

public sealed class LegalEntityReaderTests
{
    [Fact]
    public async Task ReturnsOnlyMatchingNonDeletedTenantEntity()
    {
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var repo = Substitute.For<ILegalEntityRepository>();
        var entity = new LegalEntity { Id = entityId, TenantId = tenantId, Name = "Company", Country = "EG", IsActive = true };
        repo.GetByIdAsync(entityId, Arg.Any<CancellationToken>()).Returns(entity);
        var reader = new LegalEntityReader(repo);

        var own = await reader.GetByIdAsync(tenantId, entityId);
        var other = await reader.GetByIdAsync(Guid.NewGuid(), entityId);
        entity.IsDeleted = true;
        var deleted = await reader.GetByIdAsync(tenantId, entityId);

        Assert.True(own.IsSuccess);
        Assert.Equal(entityId, own.Value.Id);
        Assert.True(other.IsFailure);
        Assert.True(deleted.IsFailure);
    }

    [Fact]
    public async Task RejectsEmptyTenantWithoutQueryingRepository()
    {
        var repo = Substitute.For<ILegalEntityRepository>();
        var result = await new LegalEntityReader(repo).GetByIdAsync(Guid.Empty, Guid.NewGuid());
        Assert.True(result.IsFailure);
        await repo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }
}
