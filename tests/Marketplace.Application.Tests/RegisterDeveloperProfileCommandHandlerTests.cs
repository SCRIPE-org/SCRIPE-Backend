using System;
using System.Threading;
using System.Threading.Tasks;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Core.Application.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

public sealed class RegisterDeveloperProfileCommandHandlerTests
{
    private readonly IDeveloperProfileRepository _repo = Substitute.For<IDeveloperProfileRepository>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

    private RegisterDeveloperProfileCommandHandler CreateHandler()
    {
        return new RegisterDeveloperProfileCommandHandler(_repo, _uow);
    }

    [Fact]
    public async Task Handle_ShouldRegisterSuccessfully_WhenProfileDoesNotExist()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _repo.GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);

        var handler = CreateHandler();
        var command = new RegisterDeveloperProfileCommand(
            TenantId: tenantId,
            DeveloperName: "Test Dev",
            Website: "https://test.dev",
            SupportEmail: "support@test.dev",
            Bio: "Developer Bio"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        await _repo.Received(1).AddAsync(Arg.Any<DeveloperProfile>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenProfileAlreadyExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var existingProfile = new DeveloperProfile { Id = Guid.NewGuid(), TenantId = tenantId };

        _repo.GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(existingProfile);

        var handler = CreateHandler();
        var command = new RegisterDeveloperProfileCommand(
            TenantId: tenantId,
            DeveloperName: "Test Dev",
            Website: "https://test.dev",
            SupportEmail: "support@test.dev",
            Bio: "Developer Bio"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("Conflict");

        await _repo.DidNotReceive().AddAsync(Arg.Any<DeveloperProfile>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
