using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

public sealed class GetAvailabilityCalendarByIdQueryHandlerTests
{
    private readonly IAvailabilityCalendarRepository _repository =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetAvailabilityCalendarByIdQueryHandler _handler;

    public GetAvailabilityCalendarByIdQueryHandlerTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetAvailabilityCalendarByIdQueryHandler(
            _repository,
            _idEncryption,
            _mapper,
            _l,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetAvailabilityCalendarByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ResourceId = Guid.NewGuid(),
            TimeZoneId = "UTC",
        };
        var expectedResponse = new AvailabilityCalendarResponse(
            query.Id,
            "encrypted-resource-id",
            "UTC",
            DateTime.UtcNow,
            null,
            AvailabilityCalendarStatus.Active,
            [],
            1,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdWithWindowsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<AvailabilityCalendarResponse>(existingEntity).Returns(expectedResponse);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetAvailabilityCalendarByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository
            .DidNotReceive()
            .GetByIdWithWindowsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetAvailabilityCalendarByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdWithWindowsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnIdenticalNotFound_ForNonexistentAndForeignTenantIds()
    {
        // BaseDbContext.ApplyTenantFilters (Core.Infrastructure.Database) transparently excludes
        // another tenant's rows from every query built on AsNoTracking()/GetByIdWithWindowsAsync —
        // including this repository's. A foreign-tenant id and a genuinely nonexistent id
        // therefore both surface as `null` from the repository with no way for the handler (or an
        // external caller) to distinguish them. This test proves the handler's observable
        // behavior is identical for both, which is what makes id enumeration unproductive for an
        // attacker. The mocked repository stands in for the real EF global query filter here;
        // TenantQueryFilterTests (tests/API.IntegrationTests/Persistence) exercises the actual
        // filter mechanism against a live database.
        var nonexistentQuery = new GetAvailabilityCalendarByIdQuery("encrypted-nonexistent-id");
        var nonexistentGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(nonexistentQuery.Id).Returns(nonexistentGuid);
        _repository
            .GetByIdWithWindowsAsync(nonexistentGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var foreignTenantQuery = new GetAvailabilityCalendarByIdQuery(
            "encrypted-foreign-tenant-id"
        );
        var foreignTenantGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(foreignTenantQuery.Id).Returns(foreignTenantGuid);
        // Simulates a row that genuinely exists but belongs to a different tenant: the global
        // query filter means GetByIdWithWindowsAsync returns null exactly as it would for an id
        // that was never assigned at all.
        _repository
            .GetByIdWithWindowsAsync(foreignTenantGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var nonexistentResult = await _handler.Handle(nonexistentQuery, CancellationToken.None);
        var foreignTenantResult = await _handler.Handle(foreignTenantQuery, CancellationToken.None);

        nonexistentResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.Error.Code.Should().Be(nonexistentResult.Error.Code);
        foreignTenantResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
