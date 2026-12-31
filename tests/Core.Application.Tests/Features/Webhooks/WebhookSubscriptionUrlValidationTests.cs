using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

public sealed class WebhookSubscriptionUrlValidationTests
{
    [Theory]
    [InlineData("http://hooks.example.com/callback")]
    [InlineData("https://localhost/callback")]
    [InlineData("https://127.0.0.1/callback")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    public async Task UpdateWebhookSubscriptionCommandHandler_RejectsUnsafeUrls(string unsafeUrl)
    {
        var repo = Substitute.For<IWebhookRepository>();
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var subId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        idEnc.TryDecrypt("enc_sub").Returns(subId);

        var existing = new WebhookSubscription
        {
            Id = subId,
            TenantId = tenantId,
            Url = "https://safe.example.com/hook",
            Events = ["booking.created"],
            Secret = "sec",
            Scope = WebhookScope.TenantOnly,
        };
        repo.GetByIdAsync(subId, Arg.Any<CancellationToken>()).Returns(existing);

        var caller = FakeCurrentUser.SuperUser().ForTenant(tenantId);
        var handler = new UpdateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                "enc_sub",
                Url: unsafeUrl,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.InvalidUrl");
        existing.Url.Should().Be("https://safe.example.com/hook");
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("http://hooks.example.com/callback")]
    [InlineData("https://127.0.0.1/callback")]
    [InlineData("https://localhost:8443/callback")]
    public void Validators_RejectUnsafeUrlsOnCreateAndUpdate(string unsafeUrl)
    {
        var cmdValidator =
            new Core.Application.Features.Webhooks.Validators.UpdateWebhookSubscriptionCommandValidator();
        var v1 = cmdValidator.Validate(
            new UpdateWebhookSubscriptionCommand(
                "enc_sub",
                Url: unsafeUrl,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null
            )
        );
        v1.IsValid.Should().BeFalse();

        var v2 =
            new Core.Application.Features.Webhooks.Validators.UpdateWebhookSubscriptionCommandValidator().Validate(
                new UpdateWebhookSubscriptionCommand(
                    "enc_sub",
                    Url: unsafeUrl,
                    Description: null,
                    Events: null,
                    Scope: null,
                    MaxRetries: null,
                    MaxConsecutiveFailures: null
                )
            );
        v2.IsValid.Should().BeFalse();

        var v3 =
            new Core.Application.Features.Webhooks.Validators.CreateWebhookSubscriptionCommandValidator().Validate(
                new CreateWebhookSubscriptionCommand(unsafeUrl, null, ["booking.created"])
            );
        v3.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validators_AllowValidHttpsUrl()
    {
        var v1 =
            new Core.Application.Features.Webhooks.Validators.UpdateWebhookSubscriptionCommandValidator().Validate(
            new UpdateWebhookSubscriptionCommand(
                "enc_sub",
                Url: "https://webhooks.partner.com/events",
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null
            )
        );
        var v2 =
            new Core.Application.Features.Webhooks.Validators.CreateWebhookSubscriptionCommandValidator().Validate(
                new CreateWebhookSubscriptionCommand(
                    "https://webhooks.partner.com/events",
                    null,
                    ["booking.created"]
                )
            );

        v1.IsValid.Should().BeTrue();
        v2.IsValid.Should().BeTrue();
    }
}
