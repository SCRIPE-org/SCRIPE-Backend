using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Entitlements.Application.Commands.Billing.SendInvoiceEmail;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for the six Entitlements
/// Billing/Connect handlers with the simple single/double-id decode shape
/// (recovery Batch 3). Same defect class as every other module fixed this
/// recovery: throwing Decrypt + dead Guid.Empty guard instead of TryDecrypt.
/// Uses the REAL IdEncryptionService.
/// </summary>
public sealed class EntitlementsBillingConnectMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    public static TheoryData<string> BadIds() =>
        new() { "not-a-valid-encrypted-payload!!", "undefined", "", "AAAA" };

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["stripeConnect.invalidTenantId"].Returns("Invalid tenant id");
        return localizer;
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task CreatePaymentLink_BadTenantId_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new CreatePaymentLinkCommandHandler(
            Substitute.For<IPaymentGatewayResolver>(),
            Substitute.For<IEditionRepository>(),
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            _realIdEncryption,
            Localizer()
        );
        var command = new CreatePaymentLinkCommand(badId, "enc-edition-id", "Monthly", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task CreatePaymentLink_BadEditionId_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new CreatePaymentLinkCommandHandler(
            Substitute.For<IPaymentGatewayResolver>(),
            Substitute.For<IEditionRepository>(),
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            _realIdEncryption,
            Localizer()
        );
        var validTenantId = _realIdEncryption.Encrypt(Guid.NewGuid());
        var command = new CreatePaymentLinkCommand(validTenantId, badId, "Monthly", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task SendInvoiceEmail_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new SendInvoiceEmailCommandHandler(
            Substitute.For<IInvoiceRepository>(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<ITenantAdminEmailResolver>(),
            Substitute.For<IEmailSender>(),
            _realIdEncryption,
            Substitute.For<AstraFlow.Mediator.ISender>(),
            Substitute.For<ITenantUrlResolver>(),
            Substitute.For<ILogger<SendInvoiceEmailCommandHandler>>(),
            Substitute.For<Core.Application.Authorization.IPermissionChecker>()
        );
        var command = new SendInvoiceEmailCommand(badId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task CreateConnectAccount_ReturnsValidationError_NotThrow(string badId)
    {
        var handler = new CreateConnectAccountCommandHandler(
            Substitute.For<ITenantStripeAccountRepository>(),
            Substitute.For<IStripeConnectService>(),
            _realIdEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Localizer(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<ILogger<CreateConnectAccountCommandHandler>>()
        );
        var command = new CreateConnectAccountCommand(badId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task RefreshOnboardingLink_ReturnsValidationError_NotThrow(string badId)
    {
        var handler = new RefreshOnboardingLinkCommandHandler(
            Substitute.For<ITenantStripeAccountRepository>(),
            Substitute.For<IStripeConnectService>(),
            _realIdEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Localizer(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<ILogger<RefreshOnboardingLinkCommandHandler>>()
        );
        var command = new RefreshOnboardingLinkCommand(badId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task SyncCurrentTenantConnectAccount_ReturnsValidationError_NotThrow(string badId)
    {
        var handler = new SyncCurrentTenantConnectAccountCommandHandler(
            Substitute.For<ITenantStripeAccountRepository>(),
            Substitute.For<IStripeConnectService>(),
            Substitute.For<IEditionRepository>(),
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IConnectPlatformSettingsRepository>(),
            _realIdEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Localizer(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<ILogger<SyncCurrentTenantConnectAccountCommandHandler>>()
        );
        var command = new SyncCurrentTenantConnectAccountCommand(badId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateTenantCommissionRate_ReturnsValidationError_NotThrow(string badId)
    {
        var handler = new UpdateTenantCommissionRateCommandHandler(
            Substitute.For<ITenantStripeAccountRepository>(),
            _realIdEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Localizer(),
            Substitute.For<ITenantInfoResolver>(),
            Substitute.For<ILogger<UpdateTenantCommissionRateCommandHandler>>()
        );
        var command = new UpdateTenantCommissionRateCommand(badId, 0.1m);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
    }
}
