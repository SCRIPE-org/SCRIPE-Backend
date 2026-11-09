using System.Threading;
using AwesomeAssertions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace API.IntegrationTests.BackgroundJobs;

public class PendingSignupReaperJobTests
{
    private readonly ISignupSessionRepository _sessions =
        Substitute.For<ISignupSessionRepository>();
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IConfiguration _configuration;
    private readonly ILogger<PendingSignupReaperJob> _logger = Substitute.For<
        ILogger<PendingSignupReaperJob>
    >();
    private readonly PendingSignupReaperJob _sut;

    public PendingSignupReaperJobTests()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            { "Signup:ReclamationTtlHours", "48" },
            { "Signup:PendingTtlHours", "24" },
            { "Signup:OrphanTtlHours", "1" },
        };

        _configuration = new ConfigurationBuilder().AddInMemoryCollection(inMemorySettings).Build();

        _sut = new PendingSignupReaperJob(
            _sessions,
            _tenantRepository,
            _unitOfWork,
            _configuration,
            _logger
        );
    }

    [Fact]
    public async Task ExecuteAsync_WhenFailedSessionsOlderThanReclamationTtl_ShouldDeleteTenant()
    {
        // Arrange

        var tenantId = Guid.NewGuid();
        var session = new SignupSession
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Status = SignupSessionStatus.Failed,
            CreatedAt = DateTime.UtcNow.AddHours(-50), // Older than 48 hours
        };
        var tenant = new Tenant { Id = tenantId, Name = "Stale Tenant" };

        _sessions
            .GetStaleByStatusAsync(
                SignupSessionStatus.Failed,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { session });
        _sessions
            .GetStaleAwaitingPaymentAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<SignupSession>());
        _sessions
            .GetStaleByStatusAsync(
                SignupSessionStatus.Pending,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<SignupSession>());

        _tenantRepository.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);

        // Act
        await _sut.ExecuteAsync(CancellationToken.None);

        // Assert
        _tenantRepository.Received(1).Delete(tenant);
        await _sessions.Received(1).UpdateAsync(session, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenFailedSessionsNewerThanReclamationTtl_ShouldNotDeleteTenant()
    {
        // Arrange
        _sessions
            .GetStaleByStatusAsync(
                SignupSessionStatus.Failed,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<SignupSession>()); // Query with cutoff returns empty
        _sessions
            .GetStaleAwaitingPaymentAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<SignupSession>());
        _sessions
            .GetStaleByStatusAsync(
                SignupSessionStatus.Pending,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<SignupSession>());

        // Act
        await _sut.ExecuteAsync(CancellationToken.None);

        // Assert
        _tenantRepository.DidNotReceive().Delete(Arg.Any<Tenant>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
