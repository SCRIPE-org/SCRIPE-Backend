using AwesomeAssertions;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.CrossModule;
using Xunit;

namespace OrganizationCore.Application.Tests.CrossModule;

public sealed class SiteReaderTests
{
    private readonly ISiteRepository _repository = Substitute.For<ISiteRepository>();
    private readonly SiteReader _reader;

    public SiteReaderTests()
    {
        _reader = new SiteReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var site = new Site
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Downtown Court",
            TimeZone = "Africa/Cairo",
        };
        _repository.GetByIdAsync(site.Id, Arg.Any<CancellationToken>()).Returns(site);

        var result = await _reader.GetByIdAsync(tenantId, site.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.SiteId.Should().Be(site.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.Name.Should().Be("Downtown Court");
        result.Value.TimeZone.Should().Be("Africa/Cairo");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentSite_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        _repository.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        var result = await _reader.GetByIdAsync(tenantId, siteId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_SiteBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var foreignSite = new Site
        {
            Id = siteId,
            TenantId = foreignTenantId,
            Name = "Someone Else's Site",
        };
        _repository.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(foreignSite);
        _repository.GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>()).Returns((Site?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            siteId,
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
                "a foreign site and a non-existent site must be enumeration-safe: identical to the caller"
            );
    }
}
