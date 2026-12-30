using System.Linq.Expressions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyEntitlementTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IRepository<ApiKey, Guid> _keys = Substitute.For<IRepository<ApiKey, Guid>>();
    private readonly IIntegrationsUnitOfWork _work = Substitute.For<IIntegrationsUnitOfWork>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();

    [Fact]
    public async Task DisabledIntegrationsRejectsCreationBeforeQuotaLookup()
    {
        _features.IsEnabledAsync(_tenantId, "Integrations.Enabled", default).Returns(false);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Forbidden");
        await _features.Received(1).IsEnabledAsync(_tenantId, "Integrations.Enabled", default);
        await _features
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _keys.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public async Task ExhaustedTenantQuotaRejectsCreationWithoutWriting(int limit, int used)
    {
        EnableIntegrations(limit, used);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ApiKey.QuotaExceeded");
        await AssertQuotaReadAsync();
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    public async Task InvalidNegativeLimitStopsBeforeReadingOrIssuingAKey(int limit)
    {
        EnableIntegrations(limit, used: 0);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ServiceUnavailable);
        result.Error.Code.Should().Be("ApiKey.QuotaUnavailable");
        ErrorResponse.FromError(result.Error).StatusCode.Should().Be(503);
        await _features
            .Received(1)
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default);
        _keys.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task AnotherTenantsKeyDoesNotConsumeTheLastAvailableSlot()
    {
        EnableIntegrations(limit: 2, used: 1);

        var result = await CreateAsync();

        result.IsSuccess.Should().BeTrue();
        await AssertQuotaReadAsync();
        await _keys.Received(1).AddAsync(Arg.Is<ApiKey>(key => key.TenantId == _tenantId), default);
        await _work.Received(1).SaveChangesAsync(default);
    }

    private void EnableIntegrations(int limit, int used)
    {
        _features.IsEnabledAsync(_tenantId, "Integrations.Enabled", default).Returns(true);
        _features
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default)
            .Returns(limit);
        var existing = Enumerable
            .Range(0, used)
            .Select(_ => new ApiKey { TenantId = _tenantId })
            .Append(new ApiKey { TenantId = Guid.NewGuid() })
            .ToArray();
        _keys
            .CountAsync(Arg.Any<Expression<Func<ApiKey, bool>>>(), default)
            .Returns(call => existing.Count(call.Arg<Expression<Func<ApiKey, bool>>>().Compile()));
    }

    private Task<Result<CreateApiKeyResult>> CreateAsync()
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.ClaimTenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        var gate = new FeatureCheckBehavior<CreateApiKeyCommand, Result<CreateApiKeyResult>>(
            _features,
            user,
            Substitute.For<ILocalizer>()
        );
        var handler = new CreateApiKeyCommandHandler(_keys, _work, _ids, _features);
        var command = new CreateApiKeyCommand(_tenantId, "Reporting", "apikeys.view", 30);
        return gate.Handle(command, () => handler.Handle(command, default), default);
    }

    private async Task AssertQuotaReadAsync()
    {
        await _features
            .Received(1)
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default);
        await _keys.Received(1).CountAsync(Arg.Any<Expression<Func<ApiKey, bool>>>(), default);
    }

    private async Task AssertNoIssuanceAsync()
    {
        await _keys.DidNotReceive().AddAsync(Arg.Any<ApiKey>(), Arg.Any<CancellationToken>());
        await _work.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _ids.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }
}
