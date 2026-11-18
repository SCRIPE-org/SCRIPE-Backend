using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Events;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.ActivatePlugin;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Events;
using Plugins.Domain.Interfaces;
using Xunit;

namespace Plugins.Application.Tests;

public sealed class ActivatePluginCommandHandlerTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly IDomainEventPublisher _eventPublisher =
        Substitute.For<IDomainEventPublisher>();

    private ActivatePluginCommandHandler CreateHandler()
    {
        return new ActivatePluginCommandHandler(_installationRepo, _uow, _eventPublisher);
    }

    [Fact]
    public async Task Handle_ShouldActivatePluginSuccessfully_WhenInstallationExistsAndOwnedByTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var installation = new PluginInstallation
        {
            Id = installationId,
            TenantId = tenantId,
            Status = InstallationStatus.Disabled,
        };

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(installation);

        var handler = CreateHandler();
        var command = new ActivatePluginCommand(installationId, tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        installation.Status.Should().Be(InstallationStatus.Active);

        _installationRepo.Received(1).Update(installation);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .Received(1)
            .PublishAsync(Arg.Any<PluginActivatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenInstallationDoesNotExist()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns((PluginInstallation?)null);

        var handler = CreateHandler();
        var command = new ActivatePluginCommand(installationId, tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");

        _installationRepo.DidNotReceive().Update(Arg.Any<PluginInstallation>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PluginActivatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenInstallationOwnedByDifferentTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var alternativeTenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var installation = new PluginInstallation
        {
            Id = installationId,
            TenantId = alternativeTenantId,
            Status = InstallationStatus.Disabled,
        };

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(installation);

        var handler = CreateHandler();
        var command = new ActivatePluginCommand(installationId, tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("Forbidden");

        _installationRepo.DidNotReceive().Update(Arg.Any<PluginInstallation>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PluginActivatedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_Idempotently_WhenPluginIsAlreadyActive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var installationId = Guid.NewGuid();
        var installation = new PluginInstallation
        {
            Id = installationId,
            TenantId = tenantId,
            Status = InstallationStatus.Active,
        };

        _installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(installation);

        var handler = CreateHandler();
        var command = new ActivatePluginCommand(installationId, tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        installation.Status.Should().Be(InstallationStatus.Active);

        _installationRepo.DidNotReceive().Update(Arg.Any<PluginInstallation>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<PluginActivatedEvent>(), Arg.Any<CancellationToken>());
    }
}
