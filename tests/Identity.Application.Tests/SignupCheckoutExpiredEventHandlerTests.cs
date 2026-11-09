using AwesomeAssertions;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.EventHandlers;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public class SignupCheckoutExpiredEventHandlerTests
{
    private readonly ISignupSessionRepository _sessions =
        Substitute.For<ISignupSessionRepository>();
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ILogger<SignupCheckoutExpiredEventHandler> _logger = Substitute.For<
        ILogger<SignupCheckoutExpiredEventHandler>
    >();
    private readonly SignupCheckoutExpiredEventHandler _sut;

    public SignupCheckoutExpiredEventHandlerTests()
    {
        _sut = new SignupCheckoutExpiredEventHandler(
            _sessions,
            _tenantRepository,
            _unitOfWork,
            _logger
        );
    }

    [Fact]
    public async Task Handle_WhenSessionExistsAndAwaitingPayment_ShouldMarkFailedButPreserveTenant()
    {
        // Arrange
        var checkoutSessionId = "cs_test_123";
        var tenantId = Guid.NewGuid();
        var session = new SignupSession
        {
            Id = Guid.NewGuid(),
            ActiveCheckoutSessionId = checkoutSessionId,
            TenantId = tenantId,
            Status = SignupSessionStatus.AwaitingPayment,
        };
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Acme Preserved",
            Code = "ACME",
        };

        _sessions
            .GetByCheckoutSessionIdAsync(checkoutSessionId, Arg.Any<CancellationToken>())
            .Returns(session);
        _tenantRepository.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        var notification = new SignupCheckoutExpiredEvent(checkoutSessionId);

        // Act
        await _sut.Handle(notification, CancellationToken.None);

        // Assert
        session.Status.Should().Be(SignupSessionStatus.Failed);
        await _sessions.Received(1).UpdateAsync(session, Arg.Any<CancellationToken>());

        // Tenant must NOT be deleted
        _tenantRepository.DidNotReceive().Delete(Arg.Any<Tenant>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
