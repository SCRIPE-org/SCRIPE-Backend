using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Application.Localization;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.InstallPlugin;
using Plugins.Domain.Interfaces;
using Xunit;

namespace Plugins.Application.Tests;

public sealed class InstallPluginQuotaTests
{
    [Fact]
    public async Task Handle_WhenInstalledPluginLimitIsReached_ReturnsStandardQuotaFailure()
    {
        var tenantId = Guid.NewGuid();
        var installationRepository = Substitute.For<IPluginInstallationRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();

        featureChecker
            .GetLimitAsync(tenantId, "Plugins.MaxInstalled", Arg.Any<CancellationToken>())
            .Returns(2);
        installationRepository
            .CountActiveByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(2);

        var handler = new InstallPluginCommandHandler(
            Substitute.For<IPluginDefinitionRepository>(),
            Substitute.For<IPluginVersionRepository>(),
            installationRepository,
            Substitute.For<IPluginsUnitOfWork>(),
            Substitute.For<IDomainEventPublisher>(),
            featureChecker
        );

        var result = await handler.Handle(
            new InstallPluginCommand(Guid.NewGuid(), tenantId, Guid.NewGuid(), null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await installationRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
