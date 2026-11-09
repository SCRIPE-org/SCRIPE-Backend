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

using Entity = Venue.Domain.Entities.Reservation;

public sealed class GetReservationByIdQueryHandlerTests
{
    private readonly IReservationRepository _repository = Substitute.For<IReservationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetReservationByIdQueryHandler _handler;

    public GetReservationByIdQueryHandlerTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetReservationByIdQueryHandler(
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
        var query = new GetReservationByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ReservationNumber = "RES-20260808-ABC123",
            ResourceId = Guid.NewGuid(),
            CustomerPartyId = Guid.NewGuid(),
            BookerPartyId = Guid.NewGuid(),
            PayerPartyId = Guid.NewGuid(),
        };
        var expectedResponse = new ReservationResponse(
            query.Id,
            "RES-20260808-ABC123",
            ReservationStatus.Draft,
            "encrypted-resource-id",
            DateTime.UtcNow,
            DateTime.UtcNow.AddHours(1),
            1,
            "encrypted-customer-id",
            "encrypted-booker-id",
            "encrypted-payer-id",
            null,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<ReservationResponse>(existingEntity).Returns(expectedResponse);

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
        var query = new GetReservationByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetReservationByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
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
        // another tenant's rows from GetByIdAsync. A foreign-tenant id and a genuinely nonexistent
        // id therefore both surface as `null` from the repository with no way for the handler (or
        // an external caller) to distinguish them — this test proves the handler's observable
        // behavior is identical for both. The mocked repository stands in for the real EF global
        // query filter; TenantQueryFilterTests (tests/API.IntegrationTests/Persistence) exercises
        // the actual filter mechanism against a live database.
        var nonexistentQuery = new GetReservationByIdQuery("encrypted-nonexistent-id");
        var nonexistentGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(nonexistentQuery.Id).Returns(nonexistentGuid);
        _repository
            .GetByIdAsync(nonexistentGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var foreignTenantQuery = new GetReservationByIdQuery("encrypted-foreign-tenant-id");
        var foreignTenantGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(foreignTenantQuery.Id).Returns(foreignTenantGuid);
        _repository
            .GetByIdAsync(foreignTenantGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var nonexistentResult = await _handler.Handle(nonexistentQuery, CancellationToken.None);
        var foreignTenantResult = await _handler.Handle(foreignTenantQuery, CancellationToken.None);

        nonexistentResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.Error.Code.Should().Be(nonexistentResult.Error.Code);
        foreignTenantResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
