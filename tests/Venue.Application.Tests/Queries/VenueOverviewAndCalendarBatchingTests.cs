using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Authorization;
using Venue.Application.Queries;
using Venue.Application.Tests.Authorization;
using Venue.Application.Tests.Persistence;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Services;

namespace Venue.Application.Tests.Queries;

public sealed class VenueOverviewAndCalendarBatchingTests
{
    [Fact]
    public async Task GetVenueOverview_BatchesContactDisplayNamesOnceAcrossUpNextAndResourceActivity_IncludingNegativeHits()
    {
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var res1Id = Guid.NewGuid();
        var res2Id = Guid.NewGuid();
        var contact1Id = Guid.NewGuid();
        var contact2Id = Guid.NewGuid();
        var deletedContactId = Guid.NewGuid();
        var nowUtc = new DateTime(2026, 9, 12, 10, 0, 0, DateTimeKind.Utc);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(nowUtc);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        ids.TryDecrypt($"enc-{facilityId}").Returns(facilityId);

        var facilities = Substitute.For<IFacilityRepository>();
        facilities
            .GetByIdAsync(facilityId, Arg.Any<CancellationToken>())
            .Returns(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    Name = "Main Club",
                    VenueProfileId = Guid.NewGuid(),
                    Code = "MC",
                }
            );

        var profiles = Substitute.For<IFacilityResourceProfileRepository>();
        profiles
            .GetPagedAsync(1, 100, facilityId: facilityId, ct: Arg.Any<CancellationToken>())
            .Returns(
                (
                    (IReadOnlyList<FacilityResourceProfile>)
                        [
                            new FacilityResourceProfile
                            {
                                Id = profileId,
                                FacilityId = facilityId,
                                Name = "Courts",
                                Code = "C",
                            },
                        ],
                    1
                )
            );

        var resources = Substitute.For<ISchedulableResourceRepository>();
        resources
            .GetPagedAsync(
                1,
                100,
                facilityResourceProfileIds: Arg.Any<IReadOnlyCollection<Guid>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns(
                (
                    (IReadOnlyList<SchedulableResource>)
                        [
                            new SchedulableResource
                            {
                                Id = res1Id,
                                TenantId = tenantId,
                                FacilityResourceProfileId = profileId,
                                Name = "Court 1",
                                PublicationStatus = PublicationStatus.Published,
                            },
                            new SchedulableResource
                            {
                                Id = res2Id,
                                TenantId = tenantId,
                                FacilityResourceProfileId = profileId,
                                Name = "Court 2",
                                PublicationStatus = PublicationStatus.Published,
                            },
                        ],
                    2
                )
            );

        var r1 = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = "RES-1",
            ResourceId = res1Id,
            RequestedStartUtc = nowUtc.AddMinutes(-30),
            RequestedEndUtc = nowUtc.AddMinutes(30),
            CustomerContactId = contact1Id,
        };
        r1.TransitionTo(ReservationStatus.Held);
        r1.TransitionTo(ReservationStatus.Confirmed);

        var r2 = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = "RES-2",
            ResourceId = res2Id,
            RequestedStartUtc = nowUtc.AddHours(1),
            RequestedEndUtc = nowUtc.AddHours(2),
            CustomerContactId = deletedContactId,
        };
        r2.TransitionTo(ReservationStatus.Held);
        r2.TransitionTo(ReservationStatus.Confirmed);

        var r3 = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = "RES-3",
            ResourceId = res1Id,
            RequestedStartUtc = nowUtc.AddHours(3),
            RequestedEndUtc = nowUtc.AddHours(4),
            CustomerContactId = contact2Id,
        };
        r3.TransitionTo(ReservationStatus.Held);
        r3.TransitionTo(ReservationStatus.Confirmed);

        var reservations = Substitute.For<IReservationRepository>();
        reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OperationsCalendarAllocationPage(
                    [
                        new OperationsCalendarAllocation(r1, null),
                        new OperationsCalendarAllocation(r2, null),
                        new OperationsCalendarAllocation(r3, null),
                    ],
                    false
                )
            );

        var contactReader = Substitute.For<IContactReader>();
        contactReader
            .GetDisplayNamesByIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, string>
                {
                    [contact1Id] = "Nour El-Sherbini",
                    [contact2Id] = "Ali Farag",
                    // deletedContactId intentionally absent -> negative hit cached, 0 fallback calls!
                }
            );

        var handler = new GetVenueOverviewQueryHandler(
            facilities,
            profiles,
            resources,
            reservations,
            ids,
            currentUser,
            clock,
            Substitute.For<ILocalizer>(),
            FacilityOperationalScopeGuardTestDouble.Allow(),
            contactReader
        );

        var result = await handler.Handle(
            new GetVenueOverviewQuery($"enc-{facilityId}", "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.UpNext.Should().HaveCount(3);
        result.Value.UpNext[0].CustomerDisplayName.Should().Be("Nour El-Sherbini");
        result.Value.UpNext[1].CustomerDisplayName.Should().BeNull();
        result.Value.UpNext[2].CustomerDisplayName.Should().Be("Ali Farag");
        result.Value.ResourceActivity.Should().HaveCount(2);

        // BuildUpNextAsync preloads all 3 IDs in one batch -> BuildResourceActivityAsync hits contactNameCache (0 extra calls)
        await contactReader
            .Received(1)
            .GetDisplayNamesByIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await contactReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOperationsCalendar_FiltersResourcesThroughBatchedOperationalScopeGuard_OnceForAllResources()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var allowedProfileId = Guid.NewGuid();
        var blockedProfileId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 9, 12, 8, 0, 0, DateTimeKind.Utc));

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var allowedIds = new List<Guid>();
        var allResourceObjs = new List<SchedulableResource>();
        var encryptedInputIds = new List<string>();

        for (var i = 0; i < 12; i++)
        {
            var rId = Guid.NewGuid();
            var isAllowed = i < 9;
            if (isAllowed)
                allowedIds.Add(rId);

            var enc = $"res-{i}";
            encryptedInputIds.Add(enc);
            ids.TryDecrypt(enc).Returns(rId);
            allResourceObjs.Add(
                new SchedulableResource
                {
                    Id = rId,
                    TenantId = tenantId,
                    FacilityResourceProfileId = isAllowed ? allowedProfileId : blockedProfileId,
                    Name = $"Court {i}",
                }
            );
        }

        var profileReader = Substitute.For<IFacilityResourceProfileReader>();
        profileReader
            .GetOperationalScopeTargetsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FacilityResourceProfileScopeTarget>
                {
                    new(allowedProfileId, facilityId, siteId),
                    new(blockedProfileId, Guid.NewGuid(), siteId),
                }
            );

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .GetAccessibleResourceIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(allowedIds.ToArray());

        var guard = new VenueOperationalScopeGuard(
            currentUser,
            profileReader,
            scopeResolver,
            Substitute.For<ILocalizer>()
        );

        var resourcesRepo = Substitute.For<ISchedulableResourceRepository>();
        resourcesRepo
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(allResourceObjs);

        var reservationsRepo = Substitute.For<IReservationRepository>();
        reservationsRepo
            .GetOperationsCalendarAllocationsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OperationsCalendarAllocationPage([], false));

        var handler = new GetOperationsCalendarQueryHandler(
            reservationsRepo,
            ids,
            currentUser,
            clock,
            Substitute.For<ILocalizer>(),
            resourcesRepo,
            guard
        );

        var result = await handler.Handle(
            new GetOperationsCalendarQuery(new DateOnly(2026, 9, 12), "UTC", encryptedInputIds),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Resources.Should().HaveCount(9);

        await reservationsRepo
            .Received(1)
            .GetOperationsCalendarAllocationsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(arg =>
                    arg.Count == 9 && allowedIds.All(id => arg.Contains(id))
                ),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                500,
                Arg.Any<CancellationToken>()
            );

        await profileReader
            .Received(1)
            .GetOperationalScopeTargetsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await profileReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await scopeResolver
            .Received(1)
            .GetAccessibleResourceIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            );
        await scopeResolver
            .DidNotReceive()
            .CanAccessAsync(
                Arg.Any<Guid>(),
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task FacilityResourceProfileReader_GetOperationalScopeTargets_ExcludesSoftDeletedHierarchyRows()
    {
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        await using var harness = new ReservationRepositoryTestHarness();
        await using var ctx = harness.CreateContext(tenantId);

        var liveVenue = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            Name = "Live Venue",
            Code = "LV",
            IsActive = true,
        };
        var deletedVenue = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = siteId,
            Name = "Deleted Venue",
            Code = "DV",
            IsActive = true,
            IsDeleted = true,
        };
        ctx.VenueProfiles.AddRange(liveVenue, deletedVenue);

        var liveFacility = new Facility
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            VenueProfileId = liveVenue.Id,
            Name = "Live Facility",
            Code = "LF",
            IsActive = true,
        };
        var deletedFacility = new Facility
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            VenueProfileId = liveVenue.Id,
            Name = "Deleted Facility",
            Code = "DF",
            IsActive = true,
            IsDeleted = true,
        };
        var facilityUnderDeletedVenue = new Facility
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            VenueProfileId = deletedVenue.Id,
            Name = "Facility In Deleted Venue",
            Code = "FDV",
            IsActive = true,
        };
        ctx.Facilities.AddRange(liveFacility, deletedFacility, facilityUnderDeletedVenue);

        var liveProfile = new FacilityResourceProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityId = liveFacility.Id,
            Name = "Live Court Profile",
            Code = "LCP",
            IsActive = true,
        };
        var deletedProfile = new FacilityResourceProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityId = liveFacility.Id,
            Name = "Deleted Profile",
            Code = "DCP",
            IsActive = true,
            IsDeleted = true,
        };
        var profileInDeletedFacility = new FacilityResourceProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityId = deletedFacility.Id,
            Name = "Profile In Deleted Facility",
            Code = "PDF",
            IsActive = true,
        };
        var profileInDeletedVenue = new FacilityResourceProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityId = facilityUnderDeletedVenue.Id,
            Name = "Profile In Deleted Venue",
            Code = "PDV",
            IsActive = true,
        };
        ctx.FacilityResourceProfiles.AddRange(
            liveProfile,
            deletedProfile,
            profileInDeletedFacility,
            profileInDeletedVenue
        );
        await ctx.SaveChangesAsync();

        var reader = new FacilityResourceProfileReader(
            Substitute.For<IFacilityResourceProfileRepository>(),
            Substitute.For<IFacilityRepository>(),
            Substitute.For<IVenueProfileRepository>(),
            ctx
        );

        var targets = await reader.GetOperationalScopeTargetsAsync(
            tenantId,
            [
                liveProfile.Id,
                deletedProfile.Id,
                profileInDeletedFacility.Id,
                profileInDeletedVenue.Id,
            ],
            CancellationToken.None
        );

        targets.Should().ContainSingle();
        targets[0].FacilityResourceProfileId.Should().Be(liveProfile.Id);
        targets[0].FacilityId.Should().Be(liveFacility.Id);
        targets[0].SiteId.Should().Be(siteId);
    }
}
