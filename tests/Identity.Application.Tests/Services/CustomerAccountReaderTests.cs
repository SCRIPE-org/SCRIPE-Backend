using AstraFlow.Assertions;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Services;

public sealed class CustomerAccountReaderTests
{
    private readonly ICustomerAccountRepository _repository =
        Substitute.For<ICustomerAccountRepository>();
    private readonly CustomerAccountReader _reader;

    public CustomerAccountReaderTests()
    {
        _reader = new CustomerAccountReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var user = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "user1",
            Email = "user1@example.com",
        };
        _repository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _reader.GetByIdAsync(tenantId, user.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CustomerAccountId.Should().Be(user.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.Username.Should().Be("user1");
        result.Value.Email.Should().Be("user1@example.com");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentUser_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _repository
            .GetByIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);

        var result = await _reader.GetByIdAsync(tenantId, userId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_UserBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var foreignUser = new CustomerAccount
        {
            Id = userId,
            TenantId = foreignTenantId,
            Username = "foreign-user",
            Email = "foreign@example.com",
        };
        _repository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(foreignUser);
        _repository
            .GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>())
            .Returns((CustomerAccount?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            userId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult
            .Error.Should()
            .Be(
                absentResult.Error,
                "a foreign user and a non-existent one must be enumeration-safe: identical to the caller"
            );
    }
}
