using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Application.Tests.Persistence;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Queries;

/// <summary>
/// Verifies allowlisted server-side sorting on relational SQLite and query handler forwarding
/// for Facilities, SchedulableResources, and FacilityResourceProfiles.
/// </summary>
public sealed class VenueListSortingTests
{
    [Fact]
    public async Task FacilityRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var venueAId = Guid.NewGuid();
        var venueZId = Guid.NewGuid();
        var baseTime = new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);

        await using (var seedDb = harness.CreateContext(tenantId))
        {
            seedDb.VenueProfiles.AddRange(
                new VenueProfile
                {
                    Id = venueZId,
                    TenantId = tenantId,
                    SiteId = Guid.NewGuid(),
                    Code = "VZ",
                    Name = "Zed Campus",
                },
                new VenueProfile
                {
                    Id = venueAId,
                    TenantId = tenantId,
                    SiteId = Guid.NewGuid(),
                    Code = "VA",
                    Name = "Alpha Campus",
                }
            );
            var facB = new Facility
            {
                Id = new Guid("00000000-0000-0000-0000-000000000002"),
                TenantId = tenantId,
                VenueProfileId = venueZId,
                Code = "FAC-B",
                Name = "Same Name",
            };
            var facA = new Facility
            {
                Id = new Guid("00000000-0000-0000-0000-000000000001"),
                TenantId = tenantId,
                VenueProfileId = venueAId,
                Code = "FAC-A",
                Name = "Same Name",
            };
            var facC = new Facility
            {
                Id = new Guid("00000000-0000-0000-0000-000000000003"),
                TenantId = tenantId,
                VenueProfileId = venueAId,
                Code = "FAC-C",
                Name = "Tennis Pavilion",
            };
            seedDb.Facilities.AddRange(facB, facA, facC);
            await seedDb.SaveChangesAsync();

            // BaseDbContext stamps CreatedAt = UtcNow on Added; set deterministic timestamps on update.
            facB.CreatedAt = baseTime.AddHours(1);
            facA.CreatedAt = baseTime.AddHours(3);
            facC.CreatedAt = baseTime.AddHours(2);
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = harness.CreateContext(tenantId);
        var repo = new FacilityRepository(readDb);

        var (byCodeAsc, _) = await repo.GetPagedAsync(1, 20, null, null, "code", "asc");
        byCodeAsc.Select(x => x.Code).Should().ContainInOrder("FAC-A", "FAC-B", "FAC-C");

        var (byCodeDesc, _) = await repo.GetPagedAsync(1, 20, null, null, "code", "DESC");
        byCodeDesc.Select(x => x.Code).Should().ContainInOrder("FAC-C", "FAC-B", "FAC-A");

        var (byNameTie, _) = await repo.GetPagedAsync(1, 20, null, null, "name", "asc");
        byNameTie.Select(x => x.Code).Should().ContainInOrder("FAC-A", "FAC-B", "FAC-C");

        var (byVenueAsc, _) = await repo.GetPagedAsync(1, 20, null, null, "venueProfileId", "asc");
        byVenueAsc.Select(x => x.Code).Should().EndWith("FAC-B");

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, "invalid_field", "asc");
        fallback.Select(x => x.Code).Should().ContainInOrder("FAC-A", "FAC-C", "FAC-B");
    }

    [Fact]
    public async Task SchedulableResourceRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var baseTime = new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        var id1 = new Guid("00000000-0000-0000-0000-000000000011");
        var id2 = new Guid("00000000-0000-0000-0000-000000000012");
        var id3 = new Guid("00000000-0000-0000-0000-000000000013");

        await using (var seedDb = harness.CreateContext(tenantId))
        {
            var res2 = new SchedulableResource
            {
                Id = id2,
                TenantId = tenantId,
                FacilityResourceProfileId = Guid.NewGuid(),
                Name = "Court Beta",
                UnitCount = 2,
                PublicationStatus = PublicationStatus.Published,
            };
            var res1 = new SchedulableResource
            {
                Id = id1,
                TenantId = tenantId,
                FacilityResourceProfileId = Guid.NewGuid(),
                Name = "Court Alpha",
                UnitCount = 2,
                PublicationStatus = PublicationStatus.Draft,
            };
            var res3 = new SchedulableResource
            {
                Id = id3,
                TenantId = tenantId,
                FacilityResourceProfileId = Guid.NewGuid(),
                Name = "Court Gamma",
                UnitCount = 5,
                PublicationStatus = PublicationStatus.Published,
            };
            seedDb.SchedulableResources.AddRange(res2, res1, res3);
            await seedDb.SaveChangesAsync();

            res2.CreatedAt = baseTime.AddHours(1);
            res1.CreatedAt = baseTime.AddHours(3);
            res3.CreatedAt = baseTime.AddHours(2);
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = harness.CreateContext(tenantId);
        var repo = new SchedulableResourceRepository(readDb);

        var (byNameAsc, _) = await repo.GetPagedAsync(1, 20, null, null, null, "name", "asc");
        byNameAsc
            .Select(x => x.Name)
            .Should()
            .ContainInOrder("Court Alpha", "Court Beta", "Court Gamma");

        var (byUnitDesc, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "unitCount",
            "desc"
        );
        byUnitDesc.Select(x => x.Id).Should().ContainInOrder(id3, id1, id2);

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, null, "bogus", "asc");
        fallback
            .Select(x => x.Name)
            .Should()
            .ContainInOrder("Court Alpha", "Court Gamma", "Court Beta");
    }

    [Fact]
    public async Task VenueQueryHandlers_ForwardSortParametersToRepositories()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        var secureIds = new SecureIdMapper(new ScripeSecureIdCodec(ids));
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .GetAccessibleFacilityIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyList<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        scope
            .GetAccessibleResourceIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyList<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());

        var facRepo = Substitute.For<IFacilityRepository>();
        facRepo
            .GetAllTargetsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<(Guid, Guid, Guid)>());
        facRepo
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                "code",
                "asc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Facility>(), 0));

        var facHandler = new GetFacilitiesQueryHandler(facRepo, secureIds, scope, currentUser);
        var facRes = await facHandler.Handle(
            new GetFacilitiesQuery(1, 20, null, "code", "asc"),
            CancellationToken.None
        );
        facRes.IsSuccess.Should().BeTrue();

        var resRepo = Substitute.For<ISchedulableResourceRepository>();
        resRepo
            .GetAllTargetsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<(Guid, Guid, Guid)>());
        resRepo
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                "name",
                "desc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<SchedulableResource>(), 0));

        var resHandler = new GetSchedulableResourcesQueryHandler(
            resRepo,
            ids,
            secureIds,
            Substitute.For<ILocalizer>(),
            scope,
            currentUser
        );
        var resResult = await resHandler.Handle(
            new GetSchedulableResourcesQuery(1, 20, null, null, "name", "desc"),
            CancellationToken.None
        );
        resResult.IsSuccess.Should().BeTrue();
    }
}
