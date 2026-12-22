using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Domain.Enums;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Services;

/// <summary>
/// Resolves capability-aware guest financial summaries without fabricating paid status
/// when Finance is disabled, absent, or settlement is externally managed or non-commercial.
/// </summary>
public static class GuestFinancialSummaryResolver
{
    /// <summary>
    /// Computes the sanitized <see cref="GuestFinancialSummaryResponse"/> for a reservation.
    /// </summary>
    public static async Task<GuestFinancialSummaryResponse?> ResolveAsync(
        Guid tenantId,
        Reservation reservation,
        IFinanceReservationSummaryReader? financeReader,
        ICommercialCapabilityResolver? capabilityResolver,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(reservation);

        if (reservation.SettlementMode == CommercialSettlementMode.FreeNonCommercial)
        {
            return null;
        }

        if (reservation.SettlementMode == CommercialSettlementMode.ExternalSettlement)
        {
            var status =
                reservation.ExternalSettlementStatus == ExternalSettlementStatus.ExternallyConfirmed
                    ? nameof(ExternalSettlementStatus.ExternallyConfirmed)
                    : nameof(ExternalSettlementStatus.PendingExternalReference);

            return new GuestFinancialSummaryResponse(
                InvoiceNumber: reservation.ExternalSettlementReference,
                CurrencyCode: null,
                TotalAmount: null,
                PaidAmount: null,
                OutstandingAmount: null,
                Status: status
            );
        }

        var canUseNativeFinance = financeReader is not null;
        if (canUseNativeFinance && capabilityResolver is not null)
        {
            var capabilities = await capabilityResolver.ResolveAsync(tenantId, ct);
            canUseNativeFinance = capabilities.CanUseNativeFinance;
        }

        if (!canUseNativeFinance || financeReader is null)
        {
            return new GuestFinancialSummaryResponse(
                InvoiceNumber: null,
                CurrencyCode: null,
                TotalAmount: null,
                PaidAmount: null,
                OutstandingAmount: null,
                Status: "Unavailable"
            );
        }

        var financeResult = await financeReader.GetSummaryByReservationIdAsync(
            tenantId,
            reservation.Id,
            ct
        );
        if (!financeResult.IsSuccess || financeResult.Value is null)
        {
            return null;
        }

        var summary = financeResult.Value;
        return new GuestFinancialSummaryResponse(
            summary.InvoiceNumber,
            summary.CurrencyCode,
            summary.TotalAmount,
            summary.PaidAmount,
            summary.OutstandingAmount,
            summary.Status
        );
    }
}
