using System.IdentityModel.Tokens.Jwt;
using AstraFlow.Assertions;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.Services;

namespace Plugins.Application.Tests;

public sealed class PluginTokenAndWebhookUrlSecurityTests
{
    [Fact]
    public void GeneratePluginToken_EmitsJtiIatAndPreciseIatClaims()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "super_secret_32_byte_minimum_test_key_1234",
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        var service = new PluginTokenService(config);

        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var pluginId = Guid.NewGuid();
        var beforeSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5;

        var rawJwt = service.GeneratePluginToken(
            installationId,
            tenantId,
            pluginId,
            new[] { "bookings.read" }
        );
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(rawJwt);

        var jti = parsed.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;
        var iat = parsed.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Iat)?.Value;
        var preciseIat = parsed.Claims.FirstOrDefault(c => c.Type == "scripe_iat_ms")?.Value;

        Guid.TryParse(jti, out var parsedJti).Should().BeTrue();
        parsedJti.Should().NotBe(Guid.Empty);
        long.TryParse(iat, out var iatSeconds).Should().BeTrue();
        iatSeconds.Should().BeGreaterThanOrEqualTo(beforeSeconds);
        long.TryParse(preciseIat, out var preciseMs).Should().BeTrue();
        preciseMs.Should().BeGreaterThanOrEqualTo(beforeSeconds * 1000);
        parsed.Claims.FirstOrDefault(c => c.Type == "plugin_token")?.Value.Should().Be("true");
        parsed.Claims.FirstOrDefault(c => c.Type == "scope")?.Value.Should().Be("plugin-api");
        parsed.Claims.FirstOrDefault(c => c.Type == "operational_user")?.Value.Should().Be("false");
    }

    [Theory]
    [InlineData("http://callbacks.example.com/hook")]
    [InlineData("https://localhost/hook")]
    [InlineData("https://127.0.0.1/hook")]
    [InlineData("https://169.254.169.254/hook")]
    public async Task SubscribePluginWebhook_RejectsUnsafeCallbackUrls(string unsafeUrl)
    {
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var installationRepo = Substitute.For<IPluginInstallationRepository>();
        var subRepo = Substitute.For<IPluginWebhookSubscriptionRepository>();
        var uow = Substitute.For<IPluginsUnitOfWork>();

        installationRepo
            .GetByIdAsync(installationId, Arg.Any<CancellationToken>())
            .Returns(
                new PluginInstallation
                {
                    Id = installationId,
                    TenantId = tenantId,
                    Status = InstallationStatus.Active,
                    PermissionGrants =
                    [
                        new PluginPermissionGrant
                        {
                            Id = Guid.NewGuid(),
                            PluginInstallationId = installationId,
                            TenantId = tenantId,
                            Permission = PluginRuntimePermissions.WebhooksSubscribe,
                            GrantedByUserId = Guid.NewGuid(),
                        },
                    ],
                }
            );

        var handler = new SubscribePluginWebhookCommandHandler(installationRepo, subRepo, uow);
        var command = new SubscribePluginWebhookCommand(
            installationId,
            tenantId,
            "booking.created",
            unsafeUrl,
            installationId
        );

        var handlerResult = await handler.Handle(command, CancellationToken.None);
        handlerResult.IsFailure.Should().BeTrue();
        handlerResult.Error.Code.Should().Be("Webhook.InvalidUrl");
        await subRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var validatorResult = new SubscribePluginWebhookCommandValidator().Validate(command);
        validatorResult.IsValid.Should().BeFalse();
    }
}
