using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Settings;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class CreateSignupCheckoutSessionCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenCheckoutCreated_ReturnsCheckoutUrlAndSessionIdForRecoveryPolling()
    {
        var editionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        PendingSignupSession? capturedSession = null;

        var pendingSessions = Substitute.For<IPendingSignupSessionRepository>();
        pendingSessions
            .AddAsync(
                Arg.Do<PendingSignupSession>(s => capturedSession = s),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => call.Arg<PendingSignupSession>());

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(editionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = editionId,
                    Name = "pro",
                    IsActive = true,
                    IsSelfServiceEnabled = true,
                    AllowMonthly = true,
                    AllowYearly = true,
                    AllowLifetime = false,
                }
            );

        var priceRepo = Substitute.For<IEditionPriceRepository>();
        priceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 99m,
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(encryptedEditionId).Returns(editionId);

        var stripeCheckout = Substitute.For<IPaymentGateway>();
        stripeCheckout.GatewayName.Returns("Stripe");
        stripeCheckout
            .CreateCheckoutSessionAsync(Arg.Any<CheckoutRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                new CheckoutSessionResult
                {
                    SessionId = "cs_test_123456789012",
                    Url = "https://checkout.stripe.test/pay/cs_test_123456789012",
                }
            );

        var gatewayResolver = Substitute.For<IPaymentGatewayResolver>();
        gatewayResolver.DefaultGatewayType.Returns(PaymentGatewayType.Stripe);
        gatewayResolver.Resolve(PaymentGatewayType.Stripe).Returns(stripeCheckout);

        var brandingSettings = Options.Create(new BrandingSettings { MetricsPrefix = "scripe" });

        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new CreateSignupCheckoutSessionCommandHandler(
            pendingSessions,
            editionRepo,
            priceRepo,
            idEncryption,
            gatewayResolver,
            unitOfWork,
            Options.Create(new SignupSettings { FrontendBaseUrl = "https://app.scripe.test" }),
            brandingSettings,
            Substitute.For<ILogger<CreateSignupCheckoutSessionCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateSignupCheckoutSessionCommand(
                encryptedEditionId,
                "Monthly",
                "usd",
                " Customer@Example.COM ",
                " Acme "
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value!.CheckoutUrl.Should()
            .Be("https://checkout.stripe.test/pay/cs_test_123456789012");
        result.Value.CheckoutSessionId.Should().Be("cs_test_123456789012");
        capturedSession.Should().NotBeNull();
        capturedSession!.SessionId.Should().Be("cs_test_123456789012");
        capturedSession.PaymentGateway.Should().Be("Stripe");
        capturedSession.Status.Should().Be("CheckoutCreated");
        capturedSession.ContactEmail.Should().Be("customer@example.com");
        capturedSession.CompanyName.Should().Be("Acme");
    }

    [Fact]
    public async Task Handle_WhenDefaultGatewayIsPaymob_CreatesPaymobCheckoutAndStoresGateway()
    {
        var editionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";
        PendingSignupSession? capturedSession = null;
        CheckoutRequest? capturedCheckoutRequest = null;

        var pendingSessions = Substitute.For<IPendingSignupSessionRepository>();
        pendingSessions
            .AddAsync(
                Arg.Do<PendingSignupSession>(s => capturedSession = s),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => call.Arg<PendingSignupSession>());

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(editionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = editionId,
                    Name = "growth",
                    DisplayNameEn = "Growth",
                    IsActive = true,
                    IsSelfServiceEnabled = true,
                    AllowMonthly = true,
                }
            );

        var priceRepo = Substitute.For<IEditionPriceRepository>();
        priceRepo
            .GetAsync(editionId, Currency.EGP, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.EGP,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 1500m,
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(encryptedEditionId).Returns(editionId);

        var paymobGateway = Substitute.For<IPaymentGateway>();
        paymobGateway.GatewayName.Returns("Paymob");
        paymobGateway
            .CreateCheckoutSessionAsync(
                Arg.Do<CheckoutRequest>(r => capturedCheckoutRequest = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CheckoutSessionResult
                {
                    SessionId = "987654321",
                    Url = "https://accept.paymob.test/iframe",
                }
            );

        var gatewayResolver = Substitute.For<IPaymentGatewayResolver>();
        gatewayResolver.DefaultGatewayType.Returns(PaymentGatewayType.Paymob);
        gatewayResolver.Resolve(PaymentGatewayType.Paymob).Returns(paymobGateway);

        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new CreateSignupCheckoutSessionCommandHandler(
            pendingSessions,
            editionRepo,
            priceRepo,
            idEncryption,
            gatewayResolver,
            unitOfWork,
            Options.Create(new SignupSettings { FrontendBaseUrl = "https://app.scripe.test" }),
            Options.Create(new BrandingSettings { MetricsPrefix = "scripe" }),
            Substitute.For<ILogger<CreateSignupCheckoutSessionCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateSignupCheckoutSessionCommand(
                encryptedEditionId,
                "Monthly",
                "egp",
                "mena@example.com",
                "MENA Co"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value!.CheckoutSessionId.Should().Be("987654321");
        result.Value.CheckoutUrl.Should().Be("https://accept.paymob.test/iframe");
        capturedSession.Should().NotBeNull();
        capturedSession!.PaymentGateway.Should().Be("Paymob");
        capturedSession.SessionId.Should().Be("987654321");
        capturedCheckoutRequest.Should().NotBeNull();
        capturedCheckoutRequest!.SubscriptionId.Should().Be(capturedSession.Id);
        capturedCheckoutRequest.AmountInSmallestUnit.Should().Be(150000);
        capturedCheckoutRequest.Metadata["scripe_checkout_flow"].Should().Be("direct_signup");
        capturedCheckoutRequest.Metadata["payment_gateway"].Should().Be("Paymob");
    }

    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExistsWithDifferentEdition_ReturnsConflict()
    {
        var editionId = Guid.NewGuid();
        var encryptedEditionId = "enc_edition";

        var pendingSessions = Substitute.For<IPendingSignupSessionRepository>();
        pendingSessions
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new PendingSignupSession
            {
                Id = call.Arg<Guid>(),
                EditionId = "enc_other_edition",
                BillingCycle = "Monthly",
                Currency = "USD",
                ContactEmail = "customer@example.com",
                Status = "CheckoutCreated",
            });

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(editionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = editionId,
                    Name = "pro",
                    IsActive = true,
                    IsSelfServiceEnabled = true,
                    AllowMonthly = true,
                }
            );

        var priceRepo = Substitute.For<IEditionPriceRepository>();
        priceRepo
            .GetAsync(editionId, Currency.USD, BillingCycle.Monthly, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = Currency.USD,
                    BillingCycle = BillingCycle.Monthly,
                    Amount = 99m,
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(encryptedEditionId).Returns(editionId);

        var gatewayResolver = Substitute.For<IPaymentGatewayResolver>();
        var stripeGateway = Substitute.For<IPaymentGateway>();
        stripeGateway.GatewayName.Returns("Stripe");
        gatewayResolver.DefaultGatewayType.Returns(PaymentGatewayType.Stripe);
        gatewayResolver.Resolve(PaymentGatewayType.Stripe).Returns(stripeGateway);

        var handler = new CreateSignupCheckoutSessionCommandHandler(
            pendingSessions,
            editionRepo,
            priceRepo,
            idEncryption,
            gatewayResolver,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Options.Create(new SignupSettings { FrontendBaseUrl = "https://app.scripe.test" }),
            Options.Create(new BrandingSettings { MetricsPrefix = "scripe" }),
            Substitute.For<ILogger<CreateSignupCheckoutSessionCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateSignupCheckoutSessionCommand(
                encryptedEditionId,
                "Monthly",
                "usd",
                "customer@example.com",
                "Acme",
                "signup-idem-key-1"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(Core.Application.Localization.ErrorCodes.OperationConflict);
    }
}
