using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence.Seeding;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Verifies 2x idempotent seeding and settlement metadata integrity for the Ahly
/// <see cref="CommercialSettlementMode.ExternalSettlement"/> and
/// <see cref="CommercialSettlementMode.FreeNonCommercial"/> reservations in
/// <see cref="VenueDevDataSeeder"/>.
/// </summary>
public sealed class VenueCommercialModeDevDataSeederTests
{
    [Fact]
    public async Task SeedDevAsync_Twice_SeedsExternalSettlementAndFreeNonCommercialWithoutDuplicates()
    {
        var scripeId = Guid.NewGuid();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    scripeId,
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    IsInternal: true,
                    CountryCode: InternalTenantConstants.ScripeCountryCode
                )
            );

        await using var harness = new ReservationRepositoryTestHarness();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenantResolver);
        services.AddScoped(_ => harness.CreateContext(Guid.Empty));

        await using var sp = services.BuildServiceProvider();
        var seeder = new VenueDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = harness.CreateContext(DevSeedConstants.AhlyTenantId);

        var externalMatches = await verifyCtx
            .Reservations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                r.TenantId == DevSeedConstants.AhlyTenantId
                && r.ReservationNumber == "RES-AHLY-EXT-001"
                && !r.IsDeleted
            )
            .ToListAsync();

        var ext = Assert.Single(externalMatches);
        ext.Status.Should().Be(ReservationStatus.Confirmed);
        ext.SettlementMode.Should().Be(CommercialSettlementMode.ExternalSettlement);
        ext.ExternalSettlementStatus.Should().Be(ExternalSettlementStatus.ExternallyConfirmed);
        ext.ExternalSettlementReference.Should().Be("EXT-POS-AHLY-2026-001");
        ext.ExternalSettlementConfirmedAtUtc.Should().NotBeNull();
        ext.ExternalSettlementConfirmedByActorId.Should().Be(DevSeedConstants.AhlyFrontDeskAdminId);

        var freeMatches = await verifyCtx
            .Reservations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                r.TenantId == DevSeedConstants.AhlyTenantId
                && r.ReservationNumber == "RES-AHLY-FREE-001"
                && !r.IsDeleted
            )
            .ToListAsync();

        var free = Assert.Single(freeMatches);
        free.Status.Should().Be(ReservationStatus.Confirmed);
        free.SettlementMode.Should().Be(CommercialSettlementMode.FreeNonCommercial);
        free.ExternalSettlementStatus.Should().Be(ExternalSettlementStatus.NotApplicable);
        free.ExternalSettlementReference.Should().BeNull();
        free.PriceSnapshotId.Should().BeNull();
    }
}
