using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.SchedulableResource;

public sealed class GetSchedulableResourcePublicationChecklistQueryHandlerTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly GetSchedulableResourcePublicationChecklistQueryHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public GetSchedulableResourcePublicationChecklistQueryHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _calendars
            .HasAnyUsableActiveCalendarAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new GetSchedulableResourcePublicationChecklistQueryHandler(
            _repository,
            _idEncryption,
            _profileReader,
            _currentUser,
            _l,
            _calendars,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task Handle_ShouldReportEveryUnmetPrerequisite_NotJustTheFirst()
    {
        // A leaf resource with: no capacity policy, an archived profile, and no operating
        // policy/usage types — every one of these must show up in the same report.
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            IsComposite = false,
            UnitCount = 0,
            Capacity = null,
        };
        var query = new GetSchedulableResourcePublicationChecklistQuery("encrypted-id");

        _idEncryption.TryDecrypt(query.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        false,
                        0
                    )
                )
            );

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CanPublish.Should().BeFalse();
        result
            .Value.Blockers.Should()
            .Contain(b => b.Code == PublicationBlockerCodes.ProfileMissingOperatingPolicy);
        result
            .Value.Blockers.Should()
            .Contain(b => b.Code == PublicationBlockerCodes.ProfileMissingUsageTypes);
        result
            .Value.Blockers.Should()
            .Contain(b => b.Code == PublicationBlockerCodes.CapacityPolicyInvalid);
        result.Value.Blockers.Should().HaveCount(3);
    }

    [Fact]
    public async Task Handle_ShouldReportArchivedResourceBlocker()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            ArchivedAtUtc = DateTime.UtcNow,
            Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 },
            UnitCount = 1,
        };
        var query = new GetSchedulableResourcePublicationChecklistQuery("encrypted-id");

        _idEncryption.TryDecrypt(query.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(query, CancellationToken.None);

        result
            .Value.Blockers.Should()
            .Contain(b => b.Code == PublicationBlockerCodes.ResourceArchived);
    }

    [Fact]
    public async Task Handle_ShouldReportCanPublishTrue_WhenEveryPrerequisiteIsMet()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 },
            UnitCount = 1,
        };
        var query = new GetSchedulableResourcePublicationChecklistQuery("encrypted-id");

        _idEncryption.TryDecrypt(query.Id).Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Pitch 1",
                        true,
                        true,
                        1
                    )
                )
            );

        var result = await _handler.Handle(query, CancellationToken.None);

        result.Value.CanPublish.Should().BeTrue();
        result.Value.Blockers.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetSchedulableResourcePublicationChecklistQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldBlockLeafPublication_WhenNoUsableCalendarExists()
    {
        var id = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            UnitCount = 1,
            Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 },
        };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court 1",
                        true,
                        true,
                        1
                    )
                )
            );
        _calendars
            .HasAnyUsableActiveCalendarAsync(id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(
            new GetSchedulableResourcePublicationChecklistQuery("encrypted-id"),
            CancellationToken.None
        );

        result
            .Value.Blockers.Should()
            .ContainSingle(b => b.Code == PublicationBlockerCodes.AvailabilityCalendarMissing);
    }
}
