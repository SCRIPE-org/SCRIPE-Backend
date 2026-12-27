using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deterministic commercial settlement mode scenarios (<see cref="CommercialSettlementMode.ExternalSettlement"/>
/// and <see cref="CommercialSettlementMode.FreeNonCommercial"/>) for <see cref="VenueDevDataSeeder"/>.
/// </summary>
public partial class VenueDevDataSeeder
{
    private const string ExternalSettlementReservationNumber = "RES-AHLY-EXT-001";
    private const string ExternalSettlementDevReference = "EXT-POS-AHLY-2026-001";
    private const string FreeNonCommercialReservationNumber = "RES-AHLY-FREE-001";

    private static async Task SeedAhlyCommercialModeReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        var extResource = resources.TryGetValue("PITCH-11V11", out var mainPitch)
            ? mainPitch
            : resources.Values.FirstOrDefault(r => r.TenantId == DevSeedConstants.AhlyTenantId);
        var freeResource = resources.TryGetValue("PITCH-TRAIN-B", out var trainingPitch)
            ? trainingPitch
            : extResource;

        if (extResource is null || freeResource is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var today = now.Date;

        await UpsertAhlyCommercialModeReservationAsync(
            context,
            ExternalSettlementReservationNumber,
            extResource.Id,
            today.AddDays(20).AddHours(10),
            today.AddDays(20).AddHours(12),
            DevSeedConstants.AthleteOmarContactId,
            DevSeedConstants.ParentFaroukContactId,
            DevSeedConstants.ParentFaroukContactId,
            CommercialSettlementMode.ExternalSettlement,
            ExternalSettlementStatus.ExternallyConfirmed,
            ExternalSettlementDevReference,
            totalAmount: 1200m,
            now,
            ct
        );

        await UpsertAhlyCommercialModeReservationAsync(
            context,
            FreeNonCommercialReservationNumber,
            freeResource.Id,
            today.AddDays(21).AddHours(10),
            today.AddDays(21).AddHours(12),
            DevSeedConstants.CoachTarekContactId,
            DevSeedConstants.CoachTarekContactId,
            DevSeedConstants.CoachTarekContactId,
            CommercialSettlementMode.FreeNonCommercial,
            ExternalSettlementStatus.NotApplicable,
            externalReference: null,
            totalAmount: 0m,
            now,
            ct
        );

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded Ahly ExternalSettlement ({ExtNumber}) and FreeNonCommercial ({FreeNumber}) reservations",
            ExternalSettlementReservationNumber,
            FreeNonCommercialReservationNumber
        );
    }

    private static async Task UpsertAhlyCommercialModeReservationAsync(
        VenueDbContext context,
        string reservationNumber,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid customerContactId,
        Guid bookerContactId,
        Guid payerContactId,
        CommercialSettlementMode settlementMode,
        ExternalSettlementStatus externalStatus,
        string? externalReference,
        decimal totalAmount,
        DateTime now,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var existing = await context
            .Reservations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.TenantId == tenantId && r.ReservationNumber == reservationNumber,
                ct
            );

        if (existing is not null)
        {
            existing.RequestedStartUtc = startUtc;
            existing.RequestedEndUtc = endUtc;
            context.Entry(existing).Property(nameof(Reservation.Status)).CurrentValue =
                ReservationStatus.Confirmed;
            existing.SettlementMode = settlementMode;
            existing.ExternalSettlementStatus = externalStatus;
            existing.ExternalSettlementReference = externalReference;
            existing.ExternalSettlementConfirmedAtUtc =
                externalStatus == ExternalSettlementStatus.ExternallyConfirmed
                    ? (existing.ExternalSettlementConfirmedAtUtc ?? now)
                    : null;
            existing.ExternalSettlementConfirmedByActorId =
                externalStatus == ExternalSettlementStatus.ExternallyConfirmed
                    ? (
                        existing.ExternalSettlementConfirmedByActorId
                        ?? DevSeedConstants.AhlyFrontDeskUserId
                    )
                    : null;
            existing.PriceSnapshotId = null;
            return;
        }

        var res = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = reservationNumber,
            ResourceId = resourceId,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = 1,
            CustomerContactId = customerContactId,
            BookerContactId = bookerContactId,
            PayerContactId = payerContactId,
            PriceSnapshotId = null,
            CreatedAt = now.AddDays(-2),
        };
        res.TransitionTo(ReservationStatus.Held);
        res.TransitionTo(ReservationStatus.Confirmed);
        res.EstablishCommercialCommitment(
            settlementMode,
            facilityResourceProfileId: null,
            branchId: DevSeedConstants.AhlyMainBranchId,
            siteId: DevSeedConstants.AhlyMainSiteId,
            departmentId: null,
            currencyCode: "SAR",
            totalAmount: totalAmount,
            idempotencyKey: $"dev-seed-{reservationNumber.ToLowerInvariant()}",
            inlineExternalReference: externalReference,
            confirmedByActorId: DevSeedConstants.AhlyFrontDeskUserId,
            utcNow: now
        );
        res.ClearDomainEvents();

        await context.Reservations.AddAsync(res, ct);
    }
}
