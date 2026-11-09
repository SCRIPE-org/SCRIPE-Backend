using AwesomeAssertions;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Infrastructure.CrossModule;
using Xunit;

namespace PartyKernel.Application.Tests.CrossModule;

public sealed class PartyReaderTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly PartyReader _reader;

    public PartyReaderTests()
    {
        _reader = new PartyReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var party = new Party
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DisplayName = "Acme FC",
        };
        _repository.GetByIdAsync(party.Id, Arg.Any<CancellationToken>()).Returns(party);

        var result = await _reader.GetByIdAsync(tenantId, party.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PartyId.Should().Be(party.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.DisplayName.Should().Be("Acme FC");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentParty_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        _repository.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns((Party?)null);

        var result = await _reader.GetByIdAsync(tenantId, partyId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_PartyBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var foreignParty = new Party
        {
            Id = partyId,
            TenantId = foreignTenantId,
            DisplayName = "Someone Else's Party",
        };
        _repository.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns(foreignParty);
        _repository.GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>()).Returns((Party?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            partyId,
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
                "a foreign party and a non-existent party must be enumeration-safe: identical to the caller"
            );
    }
}
