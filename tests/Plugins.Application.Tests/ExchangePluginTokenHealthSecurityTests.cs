using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.Auth.ExchangePluginToken;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Tests;

/// <summary>
/// Verifies that <see cref="ExchangePluginTokenCommandHandler"/> fails closed when the target
/// plugin installation is inactive/deleted/mismatched or when the owning tenant is inactive,
/// suspended, or deleted.
/// </summary>
public sealed class ExchangePluginTokenHealthSecurityTests
{
    private const string RawApiKey = "scr_plug_live_test_key_123456";

    private static string Hash(string key) =>
        Convert
            .ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(key)
                )
            )
            .ToLowerInvariant();

    [Theory]
    [InlineData(InstallationStatus.Disabled, false)]
    [InlineData(InstallationStatus.Uninstalling, false)]
    [InlineData(InstallationStatus.Active, true)]
    public async Task Handle_RejectsInactiveOrDeletedInstallation(
        InstallationStatus status,
        bool isDeleted
    )
    {
        var tenantId = Guid.NewGuid();
        var installId = Guid.NewGuid();
        var apiKeyRepo = Substitute.For<IPluginApiKeyRepository>();
        var tokenService = Substitute.For<IPluginTokenService>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();

        apiKeyRepo
            .GetActiveByHashAsync(Hash(RawApiKey), installId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PluginInstallationId = installId,
                    IsActive = true,
                    PluginInstallation = new PluginInstallation
                    {
                        Id = installId,
                        TenantId = tenantId,
                        PluginDefinitionId = Guid.NewGuid(),
                        Status = status,
                        IsDeleted = isDeleted,
                    },
                }
            );

        var handler = new ExchangePluginTokenCommandHandler(
            apiKeyRepo,
            tokenService,
            uow,
            tenantResolver
        );

        var res = await handler.Handle(
            new ExchangePluginTokenCommand(RawApiKey, installId),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        tokenService.DidNotReceiveWithAnyArgs().GeneratePluginToken(default, default, default);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task Handle_RejectsInactiveSuspendedOrDeletedTenant(
        bool isActive,
        bool isSuspended,
        bool isDeleted
    )
    {
        var tenantId = Guid.NewGuid();
        var installId = Guid.NewGuid();
        var apiKeyRepo = Substitute.For<IPluginApiKeyRepository>();
        var tokenService = Substitute.For<IPluginTokenService>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();

        apiKeyRepo
            .GetActiveByHashAsync(Hash(RawApiKey), installId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PluginInstallationId = installId,
                    IsActive = true,
                    PluginInstallation = new PluginInstallation
                    {
                        Id = installId,
                        TenantId = tenantId,
                        PluginDefinitionId = Guid.NewGuid(),
                        Status = InstallationStatus.Active,
                    },
                }
            );
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Acme",
                    "ACME",
                    IsActive: isActive,
                    IsSuspended: isSuspended,
                    IsDeleted: isDeleted
                )
            );

        var handler = new ExchangePluginTokenCommandHandler(
            apiKeyRepo,
            tokenService,
            uow,
            tenantResolver
        );

        var res = await handler.Handle(
            new ExchangePluginTokenCommand(RawApiKey, installId),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        tokenService.DidNotReceiveWithAnyArgs().GeneratePluginToken(default, default, default);
    }

    [Fact]
    public async Task Handle_SucceedsWhenInstallationAndTenantAreActiveAndMatching()
    {
        var tenantId = Guid.NewGuid();
        var installId = Guid.NewGuid();
        var defId = Guid.NewGuid();
        var apiKeyRepo = Substitute.For<IPluginApiKeyRepository>();
        var tokenService = Substitute.For<IPluginTokenService>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();

        apiKeyRepo
            .GetActiveByHashAsync(Hash(RawApiKey), installId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PluginInstallationId = installId,
                    IsActive = true,
                    PluginInstallation = new PluginInstallation
                    {
                        Id = installId,
                        TenantId = tenantId,
                        PluginDefinitionId = defId,
                        Status = InstallationStatus.Active,
                    },
                }
            );
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Acme",
                    "ACME",
                    IsActive: true,
                    IsSuspended: false,
                    IsDeleted: false
                )
            );
        tokenService.GeneratePluginToken(installId, tenantId, defId).Returns("signed-jwt-token");

        var handler = new ExchangePluginTokenCommandHandler(
            apiKeyRepo,
            tokenService,
            uow,
            tenantResolver
        );

        var res = await handler.Handle(
            new ExchangePluginTokenCommand(RawApiKey, installId),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.AccessToken.Should().Be("signed-jwt-token");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_OpensAndDisposesPreAuthRlsElevationScope()
    {
        var tenantId = Guid.NewGuid();
        var installId = Guid.NewGuid();
        var defId = Guid.NewGuid();
        var apiKeyRepo = Substitute.For<IPluginApiKeyRepository>();
        var tokenService = Substitute.For<IPluginTokenService>();
        var uow = Substitute.For<IPluginsUnitOfWork>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        var elevation = Substitute.For<IRlsElevationScope>();
        var disp = Substitute.For<IDisposable>();
        elevation.Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>()).Returns(disp);

        apiKeyRepo
            .GetActiveByHashAsync(Hash(RawApiKey), installId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PluginInstallationId = installId,
                    IsActive = true,
                    PluginInstallation = new PluginInstallation
                    {
                        Id = installId,
                        TenantId = tenantId,
                        PluginDefinitionId = defId,
                        Status = InstallationStatus.Active,
                    },
                }
            );
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Acme",
                    "ACME",
                    IsActive: true,
                    IsSuspended: false,
                    IsDeleted: false
                )
            );
        tokenService.GeneratePluginToken(installId, tenantId, defId).Returns("signed-jwt-token");

        var handler = new ExchangePluginTokenCommandHandler(
            apiKeyRepo,
            tokenService,
            uow,
            tenantResolver,
            rlsElevation: elevation
        );

        var res = await handler.Handle(
            new ExchangePluginTokenCommand(RawApiKey, installId),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        elevation
            .Received(1)
            .Begin(
                RlsElevationReason.PreAuthLookup,
                "ExchangePluginTokenCommandHandler.Handle"
            );
        disp.Received(1).Dispose();
    }
}
