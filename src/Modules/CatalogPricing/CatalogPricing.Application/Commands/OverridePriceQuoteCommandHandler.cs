using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>Dedicated privileged price override path. The adjustment is gross and not
/// automatically taxed: no jurisdictional policy is inferred at this layer.</summary>
/// <summary>
/// Represents the OverridePriceQuoteCommandHandler type.
/// </summary>
public sealed class OverridePriceQuoteCommandHandler(
    IPriceQuoteRepository quotes,
    IPriceQuoteLineRepository quoteLines,
    IPriceQuoteOverrideRepository overrides,
    ISchedulableResourceReader resources,
    CatalogPricingOperationalScopeGuard scope,
    ICatalogPricingUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IIdEncryptionService ids,
    IDateTimeProvider clock,
    ILocalizer localizer,
    ILogger<OverridePriceQuoteCommandHandler> logger
) : IRequestHandler<OverridePriceQuoteCommand, Result<PriceQuoteOverrideResponse>>
{
    private const string Permission = "catalog-pricing.override-price.manage";

    public async Task<Result<PriceQuoteOverrideResponse>> Handle(
        OverridePriceQuoteCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        if (!currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                localizer["pricing.overridePermissionDenied"]
            );
        if (!currentUser.Id.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                localizer["pricing.overrideActorRequired"]
            );

        var quoteId = ids.TryDecrypt(request.PriceQuoteId);
        if (!quoteId.HasValue || quoteId.Value == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                localizer["pricing.overrideInputInvalid"]
            );
        var reason = request.Reason?.Trim();
        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (
            request.AdjustmentAmount == 0m
            || string.IsNullOrWhiteSpace(reason)
            || reason.Length > 500
            || string.IsNullOrWhiteSpace(idempotencyKey)
            || idempotencyKey.Length > 120
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                localizer["pricing.overrideInputInvalid"]
            );
        }

        var replay = await overrides.GetByIdempotencyKeyAsync(idempotencyKey, ct);
        if (replay is not null)
        {
            if (
                replay.PriceQuoteId != quoteId.Value
                || replay.AdjustmentAmount != request.AdjustmentAmount
                || !string.Equals(replay.Reason, reason, StringComparison.Ordinal)
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    localizer["pricing.overrideIdempotencyMismatch"]
                );
            }

            return ToResponse(replay, ids, wasReplay: true);
        }

        var quote = await quotes.GetByIdAsync(quoteId.Value, ct);
        if (
            quote is null
            || quote.IsDeleted
            || quote.TenantId != tenantId
            || quote.Status != PriceQuoteStatus.Active
            || quote.ExpiresAtUtc <= clock.UtcNow
            || quote.SchedulableResourceId is not Guid resourceId
        )
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                localizer["pricing.quoteUnavailableForSnapshot"]
            );
        }

        var resource = await resources.GetByIdAsync(tenantId.Value, resourceId, ct);
        if (
            !resource.IsSuccess
            || !(
                await scope.EnsureCanAccessAsync(
                    tenantId.Value,
                    resource.Value.FacilityResourceProfileId,
                    ct
                )
            ).IsSuccess
        )
            return Error.NotFound(
                ErrorCodes.NotFound,
                localizer["pricing.quoteUnavailableForSnapshot"]
            );

        var existingForQuote = await overrides.GetByQuoteIdAsync(quote.Id, ct);
        if (existingForQuote is not null)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.quoteAlreadyOverridden"]
            );

        var newTotal = quote.GrandTotal + request.AdjustmentAmount;
        if (newTotal < 0m)
            return Error.Validation(
                ErrorCodes.Range,
                localizer["pricing.overrideWouldMakeTotalNegative"]
            );

        var @override = new PriceQuoteOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PriceQuoteId = quote.Id,
            OriginalGrandTotal = quote.GrandTotal,
            AdjustmentAmount = request.AdjustmentAmount,
            OverriddenGrandTotal = newTotal,
            Reason = reason,
            ActorId = currentUser.Id.Value,
            AppliedAtUtc = clock.UtcNow,
            IdempotencyKey = idempotencyKey,
        };
        quote.GrandTotal = newTotal;
        await overrides.AddAsync(@override, ct);
        await quoteLines.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                PriceQuoteId = quote.Id,
                Description = "Manual operator price adjustment",
                LineType = PriceQuoteLineType.ManualAdjustment,
                Amount = request.AdjustmentAmount,
                SortOrder = (await quoteLines.GetByQuoteIdAsync(quote.Id, ct)).Count + 1,
            },
            ct
        );

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var concurrentReplay = await overrides.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (
                concurrentReplay is not null
                && concurrentReplay.PriceQuoteId == quote.Id
                && concurrentReplay.AdjustmentAmount == request.AdjustmentAmount
                && concurrentReplay.Reason == reason
            )
            {
                return ToResponse(concurrentReplay, ids, wasReplay: true);
            }
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.quoteAlreadyOverridden"]
            );
        }

        logger.LogInformation(
            "Price quote overridden. TenantId={TenantId} QuoteId={QuoteId} OverrideId={OverrideId} ActorId={ActorId} AdjustmentAmount={AdjustmentAmount} NewGrandTotal={NewGrandTotal}",
            tenantId.Value,
            quote.Id,
            @override.Id,
            currentUser.Id.Value,
            request.AdjustmentAmount,
            newTotal
        );
        return ToResponse(@override, ids, wasReplay: false);
    }

    private static PriceQuoteOverrideResponse ToResponse(
        PriceQuoteOverride @override,
        IIdEncryptionService ids,
        bool wasReplay
    ) =>
        new(
            ids.Encrypt(@override.Id),
            ids.Encrypt(@override.PriceQuoteId),
            @override.OriginalGrandTotal,
            @override.AdjustmentAmount,
            @override.OverriddenGrandTotal,
            @override.Reason,
            @override.AppliedAtUtc,
            wasReplay
        );
}
