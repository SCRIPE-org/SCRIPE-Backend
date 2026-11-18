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

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>
/// Unit tests for <see cref="GetAvailabilityExceptionByIdQueryHandler"/>.
/// </summary>
public sealed class GetAvailabilityExceptionByIdQueryHandlerTests
{
    private readonly IAvailabilityExceptionRepository _repository =
        Substitute.For<IAvailabilityExceptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetAvailabilityExceptionByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetAvailabilityExceptionByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetAvailabilityExceptionByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetAvailabilityExceptionByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the exception exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetAvailabilityExceptionByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var startUtc = new DateTime(2026, 8, 10, 9, 0, 0, DateTimeKind.Utc);
        var endUtc = startUtc.AddHours(2);
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ResourceId = resourceId,
            StartUtc = startUtc,
            EndUtc = endUtc,
            TimeZoneId = "UTC",
            Mode = AvailabilityExceptionMode.Closed,
            Reason = "Maintenance",
            Priority = 1,
            Source = AvailabilityExceptionSource.Manual,
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.ResourceId.Should().Be($"enc-{resourceId}");
        result.Value.StartUtc.Should().Be(startUtc);
        result.Value.EndUtc.Should().Be(endUtc);
        result.Value.TimeZoneId.Should().Be("UTC");
        result.Value.Mode.Should().Be(AvailabilityExceptionMode.Closed);
        result.Value.Reason.Should().Be("Maintenance");
        result.Value.Priority.Should().Be(1);
        result.Value.Source.Should().Be(AvailabilityExceptionSource.Manual);
    }

    /// <summary>Verifies InvalidId error is returned when the exception identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetAvailabilityExceptionByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies NotFound error is returned when the exception does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetAvailabilityExceptionByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    /// <summary>Verifies identical NotFound responses for nonexistent and cross-tenant identifiers.</summary>
    [Fact]
    public async Task Handle_ShouldReturnIdenticalNotFound_ForNonexistentAndForeignTenantIds()
    {
        var nonexistentQuery = new GetAvailabilityExceptionByIdQuery("encrypted-nonexistent-id");
        var nonexistentGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(nonexistentQuery.Id).Returns(nonexistentGuid);
        _repository
            .GetByIdAsync(nonexistentGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var foreignTenantQuery = new GetAvailabilityExceptionByIdQuery(
            "encrypted-foreign-tenant-id"
        );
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
