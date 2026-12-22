using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class BulkUpdateAdminsStatusCommandHandlerTests
{
    [Fact]
    public async Task Handle_ShouldRequestGuardianProtectionForManualDeactivation()
    {
        var adminRepository = Substitute.For<IUserRepository>();
        var auditService = Substitute.For<IAuditService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var dataScopeService = Substitute.For<IDataScopeService>();
        var tenantId = Guid.NewGuid();
        dataScopeService
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { tenantId }));
        adminRepository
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
            adminRepository,
            auditService,
            permissionCache,
            dataScopeService
        );

        var result = await handler.Handle(
            new BulkUpdateUsersStatusCommand([Guid.NewGuid()], false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await adminRepository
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
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>());
    }
}
