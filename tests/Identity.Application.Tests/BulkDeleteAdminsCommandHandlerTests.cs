using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class BulkDeleteAdminsCommandHandlerTests
{
    [Fact]
    public async Task Handle_ShouldResolveDeleteScopeAndForwardItToRepository()
    {
        var adminRepository = Substitute.For<IAdminRepository>();
        var auditService = Substitute.For<IAuditService>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();
        var dataScopeService = Substitute.For<IDataScopeService>();
        var tenantId = Guid.NewGuid();
        dataScopeService
            .GetAccessibleTenantIdsAsync("admins.delete", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { tenantId }));
        adminRepository
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var handler = new BulkDeleteAdminsCommandHandler(
            adminRepository,
            auditService,
            permissionCache,
            dataScopeService
        );

        var result = await handler.Handle(
            new BulkDeleteAdminsCommand(Ids: [Guid.NewGuid()]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await adminRepository
            .Received(1)
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.SequenceEqual(new[] { tenantId })
                ),
                Arg.Any<CancellationToken>()
            );
        await dataScopeService
            .Received(1)
            .GetAccessibleTenantIdsAsync("admins.delete", Arg.Any<CancellationToken>());
    }
}
