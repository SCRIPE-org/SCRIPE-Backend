using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Queries.Audit;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class AuditLogDetailScopeTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task Handle_DeniesTenantLogWhenResolvedScopeIsPlatformOnly()
    {
        var entry = new AuditLog { TenantId = TenantId };
        var repository = Substitute.For<IAuditLogRepository>();
        repository.GetByIdAsync(entry.Id, Arg.Any<CancellationToken>()).Returns(entry);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        var handler = new GetAuditLogDetailQueryHandler(
            repository,
            dataScope,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IIdEncryptionService>()
        );

        var result = await handler.Handle(new GetAuditLogDetailQuery(entry.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Handle_AllowsPlatformLogWhenResolvedScopeIsPlatformOnly()
    {
        var entry = new AuditLog { TenantId = null };
        var repository = Substitute.For<IAuditLogRepository>();
        repository.GetByIdAsync(entry.Id, Arg.Any<CancellationToken>()).Returns(entry);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope.GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));

        var handler = new GetAuditLogDetailQueryHandler(
            repository,
            dataScope,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IIdEncryptionService>()
        );

        var result = await handler.Handle(new GetAuditLogDetailQuery(entry.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }
}
