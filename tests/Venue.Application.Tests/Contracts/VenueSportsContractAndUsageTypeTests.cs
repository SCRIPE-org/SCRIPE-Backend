using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Contracts;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Services;

namespace Venue.Application.Tests.Contracts;

public sealed class VenueSportsContractAndUsageTypeTests
{
    [Fact]
    public async Task VenueSportsContract_ShouldDelegateAllMethodsToSportsCoreContract()
    {
        var sportId = Guid.NewGuid();
        var sportsCore = Substitute.For<ISportsCoreContract>();
        sportsCore
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<SportDto>>([
                    new(sportId, "PADEL", "Padel", "بادل", null, null, true),
                ])
            );
        sportsCore
            .GetSportByIdAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<SportDto?>(
                    new SportDto(sportId, "PADEL", "Padel", "بادل", null, null, true)
                )
            );
        sportsCore
            .IsSportValidAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(true));

        var sut = new VenueSportsContract(sportsCore);

        var active = await sut.GetActiveSportsAsync(CancellationToken.None);
        var byId = await sut.GetSportByIdAsync(sportId, CancellationToken.None);
        var valid = await sut.IsSportValidAsync(sportId, CancellationToken.None);

        Assert.True(active.IsSuccess && active.Value.Count == 1);
        Assert.True(byId.IsSuccess && byId.Value?.Id == sportId);
        Assert.True(valid.IsSuccess && valid.Value);
    }

    [Fact]
    public async Task CreateFacilityResourceProfile_WithValidEncryptedSportId_ShouldPersistSportIdAndEncryptWireResponse()
    {
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var sportId = Guid.NewGuid();

        var repo = Substitute.For<IFacilityResourceProfileRepository>();
        repo.CodeExistsAsync(facilityId, "PADEL-1", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var facilityRepo = Substitute.For<IFacilityRepository>();
        facilityRepo
            .GetByIdAsync(facilityId, Arg.Any<CancellationToken>())
            .Returns(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    IsDeleted = false,
                }
            );

        var idEnc = CreatePrefixIdEncryption();
        var uow = Substitute.For<IVenueUnitOfWork>();
        var localizer = CreateLocalizerStub();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenantId);

        var distLock = Substitute.For<IDistributedLock>();
        distLock
            .AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Substitute.For<IAsyncDisposable>());

        var scopeGuard = CreateAllowAllScopeGuard(user, facilityRepo, localizer);
        var sportsContract = Substitute.For<IVenueSportsContract>();
        sportsContract
            .IsSportValidAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(true));

        FacilityResourceProfile? captured = null;
        await repo.AddAsync(
            Arg.Do<FacilityResourceProfile>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var handler = new CreateFacilityResourceProfileCommandHandler(
            repo,
            facilityRepo,
            idEnc,
            uow,
            localizer,
            user,
            distLock,
            scopeGuard,
            sportsContract
        );

        var encryptedFacilityId = idEnc.Encrypt(facilityId);
        var encryptedSportId = idEnc.Encrypt(sportId);

        var result = await handler.Handle(
            new CreateFacilityResourceProfileCommand(
                encryptedFacilityId,
                "PADEL-1",
                "Padel Court 1",
                null,
                "COURT",
                "Asia/Riyadh",
                OperatingDays.Sunday | OperatingDays.Monday,
                new TimeOnly(8, 0),
                new TimeOnly(22, 0),
                0,
                0,
                [new UsageTypeInput("PADEL_DOUBLES", "Doubles", encryptedSportId)]
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.NotNull(captured);
        var usage = Assert.Single(captured!.UsageTypes);
        Assert.Equal(sportId, usage.SportId);

        var mapped = FacilityResourceProfileMaps.ToModel(
            captured,
            new SecureIdMapper(new ScripeSecureIdCodec(idEnc))
        );
        var mappedUsage = Assert.Single(mapped.UsageTypes);
        Assert.Equal(encryptedSportId, mappedUsage.SportId);
    }

    [Fact]
    public async Task CreateAndUpdateFacilityResourceProfile_ShouldFailClosedOnRawGuidOrUnknownSportId()
    {
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var invalidSportId = Guid.NewGuid();

        var repo = Substitute.For<IFacilityResourceProfileRepository>();
        repo.GetByIdAsync(profileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfile
                {
                    Id = profileId,
                    TenantId = tenantId,
                    FacilityId = facilityId,
                    Code = "C-1",
                    Name = "Court 1",
                    ResourceKindCode = "COURT",
                }
            );

        var facilityRepo = Substitute.For<IFacilityRepository>();
        facilityRepo
            .GetByIdAsync(facilityId, Arg.Any<CancellationToken>())
            .Returns(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    IsDeleted = false,
                }
            );

        var idEnc = CreatePrefixIdEncryption();
        var uow = Substitute.For<IVenueUnitOfWork>();
        var localizer = CreateLocalizerStub();
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(tenantId);

        var distLock = Substitute.For<IDistributedLock>();
        var scopeGuard = CreateAllowAllScopeGuard(user, facilityRepo, localizer);
        var sportsContract = Substitute.For<IVenueSportsContract>();
        sportsContract
            .IsSportValidAsync(invalidSportId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(false));

        var createHandler = new CreateFacilityResourceProfileCommandHandler(
            repo,
            facilityRepo,
            idEnc,
            uow,
            localizer,
            user,
            distLock,
            scopeGuard,
            sportsContract
        );

        var rawGuidReject = await createHandler.Handle(
            new CreateFacilityResourceProfileCommand(
                idEnc.Encrypt(facilityId),
                "C-RAW",
                "Raw Sport",
                null,
                "COURT",
                "Asia/Riyadh",
                OperatingDays.Sunday,
                new TimeOnly(8, 0),
                new TimeOnly(20, 0),
                0,
                0,
                [new UsageTypeInput("PADEL", "Padel", invalidSportId.ToString())]
            ),
            CancellationToken.None
        );
        Assert.True(rawGuidReject.IsFailure);
        Assert.Equal(ErrorCodes.InvalidId, rawGuidReject.Error.Code);

        var updateHandler = new UpdateFacilityResourceProfileCommandHandler(
            repo,
            idEnc,
            uow,
            localizer,
            scopeGuard,
            sportsContract
        );

        var unknownSportReject = await updateHandler.Handle(
            new UpdateFacilityResourceProfileCommand(
                idEnc.Encrypt(profileId),
                "C-1",
                "Court 1",
                null,
                "COURT",
                "Asia/Riyadh",
                OperatingDays.Sunday,
                new TimeOnly(8, 0),
                new TimeOnly(20, 0),
                0,
                0,
                [new UsageTypeInput("PADEL", "Padel", idEnc.Encrypt(invalidSportId))]
            ),
            CancellationToken.None
        );
        Assert.True(unknownSportReject.IsFailure);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static FacilityOperationalScopeGuard CreateAllowAllScopeGuard(
        ICurrentUser user,
        IFacilityRepository facilities,
        ILocalizer localizer
    )
    {
        var guard = Substitute.For<FacilityOperationalScopeGuard>(
            user,
            Substitute.For<IVenueProfileRepository>(),
            facilities,
            Substitute.For<IOperationalScopeAccessResolver>(),
            localizer
        );
        guard
            .EnsureCanAccessAsync(Arg.Any<Facility>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        guard
            .EnsureCanAccessAsync(Arg.Any<FacilityResourceProfile>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        return guard;
    }

    private static ILocalizer CreateLocalizerStub()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        loc.Entity(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        loc.NotFound(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        loc.AlreadyExists(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    private static IIdEncryptionService CreatePrefixIdEncryption()
    {
        var svc = Substitute.For<IIdEncryptionService>();
        svc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc:" + ci.ArgAt<Guid>(0).ToString("N"));
        svc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.ArgAt<string?>(0);
                if (
                    raw is not null
                    && raw.StartsWith("enc:", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw[4..], "N", out var g)
                )
                {
                    return (Guid?)g;
                }

                return null;
            });
        return svc;
    }
}
