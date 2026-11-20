using AstraFlow.Assertions;
using Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class GetSignupCheckoutStatusQueryHandlerTests
{
    [Fact]
    public async Task Handle_RecoveryPending_ReturnsFailedWithSupportReference()
    {
        var repo = Substitute.For<IPendingSignupSessionRepository>();
        repo.GetBySessionIdAsync(
                "cs_test_recovery_pending_123456789012",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PendingSignupSession
                {
                    Id = Guid.NewGuid(),
                    SessionId = "cs_test_recovery_pending_123456789012",
                    Status = "RecoveryPending",
                    ContactEmail = "customer@example.com",
                    EditionId = "enc-edition",
                    BillingCycle = "Monthly",
                    Currency = "USD",
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                    IsActive = true,
                }
            );

        var handler = new GetSignupCheckoutStatusQueryHandler(repo);

        var result = await handler.Handle(
            new GetSignupCheckoutStatusQuery("cs_test_recovery_pending_123456789012"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be("failed");
        result.Value.SupportReference.Should().Be("checkout-123456789012");
        result.Value.Message.Should().Contain("support review");
    }
}
