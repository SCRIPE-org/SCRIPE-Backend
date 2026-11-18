using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

/// <summary>
/// Unit tests for <see cref="GetAvailabilityCalendarByIdQueryHandler"/>.
/// </summary>
public sealed class GetAvailabilityCalendarByIdQueryHandlerTests
{
    private readonly IAvailabilityCalendarRepository _repository =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetAvailabilityCalendarByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetAvailabilityCalendarByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetAvailabilityCalendarByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetAvailabilityCalendarByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the calendar exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetAvailabilityCalendarByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var effectiveFrom = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc);
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            EffectiveFrom = effectiveFrom,
            Status = AvailabilityCalendarStatus.Active,
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdWithWindowsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.ResourceId.Should().Be($"enc-{resourceId}");
        result.Value.TimeZoneId.Should().Be("UTC");
        result.Value.EffectiveFrom.Should().Be(effectiveFrom);
        result.Value.Status.Should().Be(AvailabilityCalendarStatus.Active);
    }

    /// <summary>Verifies InvalidId error is returned when the calendar identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetAvailabilityCalendarByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository
            .DidNotReceive()
            .GetByIdWithWindowsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies NotFound error is returned when the calendar does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetAvailabilityCalendarByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdWithWindowsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    /// <summary>Verifies identical NotFound responses for nonexistent and cross-tenant identifiers.</summary>
    [Fact]
    public async Task Handle_ShouldReturnIdenticalNotFound_ForNonexistentAndForeignTenantIds()
    {
        // BaseDbContext.ApplyTenantFilters (Core.Infrastructure.Database) transparently excludes
        // another tenant's rows from every query built on AsNoTracking()/GetByIdWithWindowsAsync —
        // including this repository's. A foreign-tenant id and a genuinely nonexistent id
        // therefore both surface as `null` from the repository with no way for the handler (or an
        // external caller) to distinguish them.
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
