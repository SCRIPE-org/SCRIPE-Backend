using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.TenantDomain;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetTenantDomainsQueryHandlerTests
{
    private readonly ITenantDomainRepository _domainRepo =
        Substitute.For<ITenantDomainRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetTenantDomainsQueryHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public GetTenantDomainsQueryHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(_tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _handler = new GetTenantDomainsQueryHandler(
            _domainRepo,
            _idEncryption,
            _l,
            _currentUser,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings())
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnDomains_WhenCallerIsAPlatformAdmin()
    {
        // Null TenantId is "no tenant claim", not "trusted" -- the handler's null-tenant branch
        // now refuses unless the caller clears IsSystemProtectedAdmin, so a genuine platform
        // caller has to be modelled with the flag set, not just an absent tenant.
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _domainRepo
            .GetByTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Identity.Domain.Entities.TenantDomain>());

        var result = await _handler.Handle(
            new GetTenantDomainsQuery("encrypted-tenant-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _domainRepo.Received(1).GetByTenantIdAsync(_tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnDomains_WhenCallerRequestsTheirOwnTenant()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _domainRepo
            .GetByTenantIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Identity.Domain.Entities.TenantDomain>());

        var result = await _handler.Handle(
            new GetTenantDomainsQuery("encrypted-tenant-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Regression test: GetByTenantIdAsync bypasses the ambient tenant filter
    /// (AsNoTrackingIgnoreFilters), so without this handler-level check any admin holding the
    /// ordinary tenants.view permission could read ANY OTHER tenant's domain list — including
    /// VerificationToken, the DNS-ownership-proof secret — by changing the route id.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_AndNeverQueryTheRepository_WhenTenantBoundCallerRequestsAnotherTenant()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(
            new GetTenantDomainsQuery("encrypted-tenant-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _domainRepo
            .DidNotReceive()
            .GetByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
