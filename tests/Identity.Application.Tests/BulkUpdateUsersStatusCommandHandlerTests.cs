using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class BulkUpdateUsersStatusCommandHandlerTests
{
    [Fact]
    public async Task Handle_ShouldRequestGuardianProtectionForManualDeactivation()
    {
        var userRepository = Substitute.For<IUserRepository>();
        var auditService = Substitute.For<IAuditService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var dataScopeService = Substitute.For<IDataScopeService>();
        var tenantId = Guid.NewGuid();
        dataScopeService
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { tenantId }));
        userRepository
            .BulkUpdateStatusAsync(
                Arg.Any<IEnumerable<Guid>?>(),
                false,
                true,
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var handler = new BulkUpdateUsersStatusCommandHandler(
            userRepository,
            auditService,
            permissionCache,
            dataScopeService
        );

        var result = await handler.Handle(
            new BulkUpdateUsersStatusCommand([Guid.NewGuid()], false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await userRepository
            .Received(1)
            .BulkUpdateStatusAsync(
                Arg.Any<IEnumerable<Guid>?>(),
                false,
                true,
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.SequenceEqual(new[] { tenantId })
                ),
                Arg.Any<CancellationToken>()
            );
        await dataScopeService
            .Received(1)
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>());
    }
}
