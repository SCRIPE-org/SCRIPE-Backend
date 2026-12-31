using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

public sealed class WebhookAdmissionTests
{
    private const string Enabled = "Integrations.Webhooks.Enabled";
    private const string Limit = "Integrations.Webhooks.MaxPerTenant";
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IWebhookRepository _repository = Substitute.For<IWebhookRepository>();
    private readonly IWebhookUnitOfWork _unitOfWork = Substitute.For<IWebhookUnitOfWork>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IWebhookSecretProtector _secretProtector =
        Substitute.For<IWebhookSecretProtector>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private int _handlerCalls;

    [Fact]
    public async Task DisabledWebhooksStopBeforeHandlerOrQuotaLookup()
    {
        _features.IsEnabledAsync(_tenantId, Enabled, default).Returns(false);

        var result = await CreateAsync();

        AssertDenied(result, "Error.Forbidden");
        _handlerCalls.Should().Be(0);
        await _features.Received(1).IsEnabledAsync(_tenantId, Enabled, default);
        await _features.DidNotReceiveWithAnyArgs().GetLimitAsync(default, default!, default);
        _repository.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    public async Task ActiveSubscriptionsAtOrAboveTenantLimitStopBeforeWriting(int used, int limit)
    {
        _features.IsEnabledAsync(_tenantId, Enabled, default).Returns(true);
        _features.GetLimitAsync(_tenantId, Limit, default).Returns(limit);
        // The count must come from Total, not the one-item page.
        IReadOnlyList<WebhookSubscription> page =
            used == 0 ? [] : [new WebhookSubscription { TenantId = _tenantId, IsActive = true }];
        _repository.GetPagedAsync(1, 1, null, true, _tenantId, default).Returns((page, used));

        var result = await CreateAsync();

        AssertDenied(result, "Webhook.QuotaExceeded");
        _handlerCalls.Should().Be(1);
        await _features.Received(1).IsEnabledAsync(_tenantId, Enabled, default);
        await _features.Received(1).GetLimitAsync(_tenantId, Limit, default);
        await _repository.Received(1).GetPagedAsync(1, 1, null, true, _tenantId, default);
        _repository.ReceivedCalls().Should().ContainSingle();
    }

    private void AssertDenied(Result<WebhookSubscriptionResponse> result, string code)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(code);
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
        _ids.ReceivedCalls().Should().BeEmpty();
    }

    private Task<Result<WebhookSubscriptionResponse>> CreateAsync()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(_tenantId);
        var handler = new CreateWebhookSubscriptionCommandHandler(
            _repository,
            _unitOfWork,
            caller,
            _ids,
            _features,
            _secretProtector,
            NullLogger<CreateWebhookSubscriptionCommandHandler>.Instance
        );
        var command = new CreateWebhookSubscriptionCommand(
            "https://fixture.invalid/webhooks",
            null,
            ["customer_account.created"],
            "tenant_only"
        );
        var gate = new FeatureCheckBehavior<
            CreateWebhookSubscriptionCommand,
            Result<WebhookSubscriptionResponse>
        >(_features, caller, Substitute.For<ILocalizer>());

        return gate.Handle(
            command,
            () =>
            {
                _handlerCalls++;
                return handler.Handle(command, default);
            },
            default
        );
    }
}
