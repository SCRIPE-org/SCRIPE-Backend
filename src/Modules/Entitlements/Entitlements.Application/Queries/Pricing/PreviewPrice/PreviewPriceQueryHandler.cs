using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Pricing.PreviewPrice;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Pricing.PreviewPrice;

/// <summary>
/// Executes read operations to resolve the <see cref="PreviewPrice"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class PreviewPriceQueryHandler : IRequestHandler<PreviewPriceQuery, Result<decimal>>
{
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;

    public PreviewPriceQueryHandler(
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption
    )
    {
        _pricingService = pricingService;
        _idEncryption = idEncryption;
    }

    public async Task<Result<decimal>> Handle(PreviewPriceQuery request, CancellationToken ct)
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

        var amount = await _pricingService.PreviewInCurrencyAsync(
            editionId,
            request.Currency,
            request.Type,
            ct
        );

        return amount;
    }
}
