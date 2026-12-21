using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class TenantQuotaServiceUnlimitedTests
{
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IUserGroupRepository _userGroupRepository =
        Substitute.For<IUserGroupRepository>();
    private readonly IIdentityProviderRepository _idpRepository =
        Substitute.For<IIdentityProviderRepository>();
    private readonly IOAuthApplicationRepository _oauthAppRepository =
        Substitute.For<IOAuthApplicationRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepository =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IQuotaCounterService _quotaCounterService =
        Substitute.For<IQuotaCounterService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly TenantQuotaService _sut;

    public TenantQuotaServiceUnlimitedTests()
    {
        _localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());

        _sut = new TenantQuotaService(
            _tenantRepository,
            _adminRepository,
            _roleRepository,
            _userGroupRepository,
            _idpRepository,
            _oauthAppRepository,
            _customerAccountRepository,
            _featureChecker,
            _quotaCounterService,
            new MemoryCache(new MemoryCacheOptions()),
            _localizer
        );
    }

    [Fact]
    public async Task CanCreateAdminAsync_WhenLimitIsUnlimitedMinusOne_ReturnsSuccessWithoutAcquiringRowLock()
    {
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Admins.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        _tenantRepository
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Settings = new TenantSettings { TenantId = tenantId, MaxAdmins = -1 },
                }
            );

        var result = await _sut.CanCreateAdminAsync(tenantId);

        result.IsSuccess.Should().BeTrue();
        await _tenantRepository
            .DidNotReceive()
            .LockTenantForQuotaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _adminRepository
            .DidNotReceive()
            .CountByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CanCreateRoleAsync_WhenLimitIsUnlimitedMinusOne_ReturnsSuccessWithoutAcquiringRowLock()
    {
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Roles.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        _tenantRepository
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Settings = new TenantSettings { TenantId = tenantId, MaxRoles = -1 },
                }
            );

        var result = await _sut.CanCreateRoleAsync(tenantId);

        result.IsSuccess.Should().BeTrue();
        await _tenantRepository
            .DidNotReceive()
            .LockTenantForQuotaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _roleRepository
            .DidNotReceive()
            .CountByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(5, 2, true)]
    [InlineData(5, 5, false)]
    [InlineData(0, 0, false)]
    public async Task CanCreateAdminAsync_WhenFiniteLimitConfigured_AcquiresRowLockAndEnforcesLimit(
        int maxLimit,
        int currentCount,
        bool expectedSuccess
    )
    {
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Admins.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(maxLimit);
        _adminRepository
            .CountByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(currentCount);

        var result = await _sut.CanCreateAdminAsync(tenantId);

        await _tenantRepository
            .Received(1)
            .LockTenantForQuotaAsync(tenantId, Arg.Any<CancellationToken>());
        result.IsSuccess.Should().Be(expectedSuccess);
        if (!expectedSuccess)
        {
            result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        }
    }

    [Fact]
    public async Task CanCreateRoleAsync_WhenFiniteLimitComesFromSettingsFallback_AcquiresRowLockAndEnforcesLimit()
    {
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Roles.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        _tenantRepository
            .GetByIdAsync(tenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Settings = new TenantSettings { TenantId = tenantId, MaxRoles = 3 },
                }
            );
        _roleRepository.CountByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(3);

        var result = await _sut.CanCreateRoleAsync(tenantId);

        await _tenantRepository
            .Received(1)
            .LockTenantForQuotaAsync(tenantId, Arg.Any<CancellationToken>());
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
    }

    [Fact]
    public async Task GetQuotaStatusAsync_UsesDistributedCacheWhenProvided_AndEvictsOnResourceMutation()
    {
        var tenantId = Guid.NewGuid();
        var distCache = Substitute.For<ICacheService>();
        _featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var sutWithDist = new TenantQuotaService(
            _tenantRepository,
            _adminRepository,
            _roleRepository,
            _userGroupRepository,
            _idpRepository,
            _oauthAppRepository,
            _customerAccountRepository,
            _featureChecker,
            _quotaCounterService,
            new MemoryCache(new MemoryCacheOptions()),
            _localizer,
            distCache
        );

        await sutWithDist.GetQuotaStatusAsync(tenantId);
        await distCache
            .Received(1)
            .SetAsync(
                $"Tenant:quota_status:{tenantId:N}",
                Arg.Any<TenantQuotaStatus>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );

        await sutWithDist.OnResourceCreatedAsync(tenantId, "admin");
        await distCache
            .Received(1)
            .RemoveAsync($"Tenant:quota_status:{tenantId:N}", Arg.Any<CancellationToken>());
    }
}
