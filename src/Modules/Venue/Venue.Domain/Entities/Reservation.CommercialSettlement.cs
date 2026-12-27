using Core.Domain.Enums;
using Core.Domain.Events;

namespace Venue.Domain.Entities;

/// <summary>
/// Commercial settlement mode tracking and external settlement confirmation lifecycle for <see cref="Reservation"/>.
/// </summary>
public partial class Reservation
{
    /// <summary>
    /// Configures commercial settlement metadata upon confirmation and emits a canonical outbox
    /// commitment event (plus external confirmation fact when an inline reference is supplied).
    /// </summary>
    public void EstablishCommercialCommitment(
        CommercialSettlementMode settlementMode,
        Guid? facilityResourceProfileId,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId,
        string? currencyCode,
        decimal? totalAmount,
        string idempotencyKey,
        string? inlineExternalReference,
        Guid? confirmedByActorId,
        DateTime utcNow
    )
    {
        if (
            TenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || Status != ReservationStatus.Confirmed
        )
        {
            throw new InvalidOperationException(
                "A commercial commitment event requires a confirmed, tenant-owned reservation."
            );
        }

        if (totalAmount.HasValue && totalAmount.Value < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(totalAmount),
                "Reservation commercial commitment amount cannot be negative."
            );
        }

        string? normalizedCurrency = null;
        if (!string.IsNullOrWhiteSpace(currencyCode))
        {
            normalizedCurrency = currencyCode.Trim().ToUpperInvariant();
            if (normalizedCurrency.Length != 3 || !normalizedCurrency.All(char.IsLetter))
            {
                throw new ArgumentException(
                    "Currency code must be a three-letter ISO 4217 code.",
                    nameof(currencyCode)
                );
            }
        }
        else if (totalAmount.HasValue && totalAmount.Value > 0m)
        {
            throw new ArgumentException(
                "A three-letter ISO 4217 currency code is required for a priced reservation commitment.",
                nameof(currencyCode)
            );
        }

        SettlementMode = settlementMode;
        var trimmedRef = string.IsNullOrWhiteSpace(inlineExternalReference)
            ? null
            : inlineExternalReference.Trim();

        if (settlementMode == CommercialSettlementMode.ExternalSettlement && trimmedRef is not null)
        {
            if (trimmedRef.Length > 200)
            {
                throw new ArgumentException(
                    "External settlement reference cannot exceed 200 characters.",
                    nameof(inlineExternalReference)
                );
            }

            ExternalSettlementStatus = ExternalSettlementStatus.ExternallyConfirmed;
            ExternalSettlementReference = trimmedRef;
            ExternalSettlementConfirmedAtUtc = utcNow;
            ExternalSettlementConfirmedByActorId = confirmedByActorId;

            AddDomainEvent(
                new ReservationExternalSettlementConfirmedEvent(
                    tenantId,
                    Id,
                    ReservationNumber,
                    branchId,
                    siteId,
                    trimmedRef,
                    confirmedByActorId ?? Guid.Empty,
                    utcNow
                )
            );
        }
        else if (settlementMode == CommercialSettlementMode.ExternalSettlement)
        {
            ExternalSettlementStatus = ExternalSettlementStatus.PendingExternalReference;
            ExternalSettlementReference = null;
            ExternalSettlementConfirmedAtUtc = null;
            ExternalSettlementConfirmedByActorId = null;
        }
        else
        {
            ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable;
            ExternalSettlementReference = null;
            ExternalSettlementConfirmedAtUtc = null;
            ExternalSettlementConfirmedByActorId = null;
        }

        AddDomainEvent(
            new ReservationCommercialCommitmentCreatedEvent(
                tenantId,
                Id,
                ReservationNumber,
                CustomerContactId,
                PayerContactId,
                ResourceId,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId,
                PriceSnapshotId,
                SettlementMode,
                normalizedCurrency,
                totalAmount,
                RequestedStartUtc,
                RequestedEndUtc,
                "venue.reservation",
                idempotencyKey
            )
        );
    }

    /// <summary>
    /// Confirms external settlement for an externally settled reservation with an explicit reference.
    /// </summary>
    public void ConfirmExternalSettlement(
        string externalReference,
        Guid confirmedByActorId,
        DateTime confirmedAtUtc,
        Guid? branchId = null,
        Guid? siteId = null
    )
    {
        if (TenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("Reservation must belong to a tenant.");
        }

        if (SettlementMode != CommercialSettlementMode.ExternalSettlement)
        {
            throw new InvalidOperationException(
                "External settlement confirmation is only valid for ExternalSettlement reservations."
            );
        }

        var trimmed = externalReference?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > 200)
        {
            throw new ArgumentException(
                "External settlement reference must be between 1 and 200 characters.",
                nameof(externalReference)
            );
        }

        ExternalSettlementStatus = ExternalSettlementStatus.ExternallyConfirmed;
        ExternalSettlementReference = trimmed;
        ExternalSettlementConfirmedAtUtc = confirmedAtUtc;
        ExternalSettlementConfirmedByActorId = confirmedByActorId;

        AddDomainEvent(
            new ReservationExternalSettlementConfirmedEvent(
                tenantId,
                Id,
                ReservationNumber,
                branchId,
                siteId,
                trimmed,
                confirmedByActorId,
                confirmedAtUtc
            )
        );
    }
}
