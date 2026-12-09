using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Policies;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Utilities;

namespace Academy.Application.Services;

/// <summary>
/// Shared DTO projection and commercial capability resolution helpers for Academy enrollment workflows.
/// </summary>
internal static class EnrollmentCommercialHelper
{
    public static string FormatSourceReference(Guid enrollmentId) =>
        $"academy-enrollment:{enrollmentId:N}";

    public static async Task<CommercialCapabilities> ResolveCapabilitiesAsync(
        Guid tenantId,
        ICommercialCapabilityResolver? capabilityResolver,
        bool hasCatalogPricingService,
        bool hasFinanceService,
        CancellationToken ct
    )
    {
        if (capabilityResolver is not null)
        {
            return await capabilityResolver.ResolveAsync(tenantId, ct);
        }

        return new CommercialCapabilities(
            tenantId,
            CatalogPricingDeployed: hasCatalogPricingService,
            CatalogPricingEnabled: hasCatalogPricingService,
            FinanceDeployed: hasFinanceService,
            FinanceEnabled: hasFinanceService,
            VenueDeployed: false,
            VenueEnabled: false,
            SportsCoreDeployed: true,
            SportsCoreEnabled: true
        );
    }

    public static async Task<Result<CommercialSettlementMode>> ResolveSettlementModeAsync(
        CommercialCapabilities capabilities,
        ICommercialCapabilityResolver? capabilityResolver,
        CommercialSettlementMode? requestedMode,
        decimal totalAmount,
        CancellationToken ct
    )
    {
        if (capabilityResolver is not null)
        {
            return await capabilityResolver.ResolveSettlementModeAsync(
                capabilities.TenantId,
                requestedMode,
                totalAmount,
                ct
            );
        }

        if (totalAmount < 0m)
        {
            return Result.Failure<CommercialSettlementMode>(
                Error.Validation(ErrorCodes.Range, "Price amount cannot be negative.")
            );
        }

        if (requestedMode.HasValue)
        {
            if (capabilities.SupportsSettlementMode(requestedMode.Value, totalAmount))
            {
                return Result.Success(requestedMode.Value);
            }

            return Result.Failure<CommercialSettlementMode>(
                requestedMode.Value switch
                {
                    CommercialSettlementMode.NativeFinance => Error.Conflict(
                        ErrorCodes.CommercialNativeFinanceUnavailable,
                        "Native SCRIPE Finance settlement is not available for this tenant."
                    ),
                    CommercialSettlementMode.ExternalSettlement => Error.Conflict(
                        ErrorCodes.CommercialExternalSettlementConflict,
                        "External settlement cannot be used while native SCRIPE Finance is active for this tenant."
                    ),
                    CommercialSettlementMode.FreeNonCommercial => Error.Conflict(
                        ErrorCodes.CommercialFreeSettlementRequiresZeroTotal,
                        "Free non-commercial settlement is only permitted when total amount is zero."
                    ),
                    _ => Error.Validation(
                        ErrorCodes.InvalidFormat,
                        "Unknown commercial settlement mode."
                    ),
                }
            );
        }

        return Result.Success(capabilities.GetDefaultSettlementMode(totalAmount));
    }

    public static EnrollmentDto ToDto(
        AcademyEnrollment enrollment,
        AcademyAthlete? athlete,
        ProgramOffering offering,
        int? competitionAge = null
    )
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            enrollment.OfferingId,
            offering.NameEn,
            offering.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes,
            enrollment.PayerPartyId,
            enrollment.TrialId,
            athlete?.DateOfBirth,
            athlete != null ? AgePolicy.ExactAge(athlete.DateOfBirth, today) : null,
            competitionAge,
            enrollment.IsAgeOverride,
            enrollment.SettlementMode,
            enrollment.ExternalSettlementStatus,
            enrollment.ExternalSettlementReference,
            enrollment.ExternalSettlementConfirmedAtUtc
        );
    }
}
