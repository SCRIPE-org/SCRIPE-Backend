using Core.Domain.Enums;
using Core.Domain.Events;

namespace Academy.Domain.Entities;

/// <summary>
/// Commercial settlement mode tracking and billing outbox commitment lifecycle for <see cref="AcademyEnrollment"/>.
/// </summary>
public sealed partial class AcademyEnrollment
{
    /// <summary>
    /// Configures commercial settlement metadata upon enrollment creation and emits the
    /// canonical <see cref="EnrollmentBillingRequestedEvent"/> outbox fact.
    /// </summary>
    public void EstablishCommercialCommitment(
        CommercialSettlementMode settlementMode,
        Guid customerPartyId,
        Guid payerPartyId,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId,
        string currencyCode,
        decimal totalAmount,
        string idempotencyKey,
        string? inlineExternalReference,
        Guid? confirmedByActorId,
        DateTime utcNow
    )
    {
        if (TenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Enrollment commercial commitment requires a tenant-owned enrollment."
            );
        }

        if (totalAmount < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(totalAmount),
                "Enrollment amount cannot be negative."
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

        var normalizedCurrency = string.IsNullOrWhiteSpace(currencyCode)
            ? "SAR"
            : currencyCode.Trim().ToUpperInvariant();

        AddDomainEvent(
            new EnrollmentBillingRequestedEvent(
                TenantId: tenantId,
                EnrollmentId: Id,
                OfferingId: OfferingId,
                AthleteId: AthleteId,
                CustomerPartyId: customerPartyId,
                PayerPartyId: payerPartyId,
                BranchId: branchId,
                SiteId: siteId,
                DepartmentId: departmentId,
                CatalogPriceQuoteId: CatalogPriceId,
                SettlementMode: SettlementMode,
                CurrencyCode: normalizedCurrency,
                TotalAmount: totalAmount,
                SourceEntityTypeKey: "academy.enrollment",
                SourceReference: $"academy-enrollment:{Id:N}",
                IdempotencyKey: idempotencyKey
            )
        );
    }

    /// <summary>
    /// Confirms external settlement for an externally settled enrollment with an explicit reference.
    /// </summary>
    public void ConfirmExternalSettlement(
        string externalReference,
        Guid confirmedByActorId,
        DateTime confirmedAtUtc
    )
    {
        if (TenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("Enrollment must belong to a tenant.");
        }

        if (SettlementMode != CommercialSettlementMode.ExternalSettlement)
        {
            throw new InvalidOperationException(
                "External settlement confirmation is only valid for ExternalSettlement enrollments."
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
    }
}
