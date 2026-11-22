using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Represents the CreateTaxCategoryCommandHandler type.
/// </summary>
public sealed class CreateTaxCategoryCommandHandler(
    ITaxCategoryRepository taxes,
    ICatalogPricingUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IIdEncryptionService ids,
    ILocalizer localizer,
    ILogger<CreateTaxCategoryCommandHandler> logger
) : IRequestHandler<CreateTaxCategoryCommand, Result<TaxCategoryResponse>>
{
    private const string Permission = "catalog-pricing.apply-discount-tax.manage";

    public async Task<Result<TaxCategoryResponse>> Handle(
        CreateTaxCategoryCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                localizer["pricing.tenantRequired"]
            );
        if (!currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, localizer["pricing.taxPermissionDenied"]);

        var name = request.Name?.Trim();
        var code = request.Code?.Trim().ToUpperInvariant();
        if (
            string.IsNullOrWhiteSpace(name)
            || name.Length > 200
            || string.IsNullOrWhiteSpace(code)
            || code.Length > 50
            || request.RatePercentage < 0m
            || request.RatePercentage > 1m
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                localizer["pricing.taxInputInvalid"]
            );
        }

        if (await taxes.CodeExistsAsync(code, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, localizer["pricing.taxCodeExists"]);

        var tax = new TaxCategory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            Name = name,
            Code = code,
            RatePercentage = request.RatePercentage,
            IsInclusive = request.IsInclusive,
            Status = TaxCategoryStatus.Active,
        };
        await taxes.AddAsync(tax, ct);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, localizer["pricing.taxCodeExists"]);
        }

        logger.LogInformation(
            "Tax category created. TenantId={TenantId} TaxCategoryId={TaxCategoryId} ActorId={ActorId}",
            tenantId.Value,
            tax.Id,
            currentUser.Id
        );
        return ToResponse(tax, ids);
    }

    internal static TaxCategoryResponse ToResponse(TaxCategory tax, IIdEncryptionService ids) =>
        new(
            ids.Encrypt(tax.Id),
            tax.Name,
            tax.Code,
            tax.RatePercentage,
            tax.IsInclusive,
            tax.Status
        );
}
