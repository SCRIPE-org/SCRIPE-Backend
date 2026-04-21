using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// PREVIEW PRICE
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class PreviewPriceQueryHandler : IQueryHandler<PreviewPriceQuery, decimal>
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
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var amount = await _pricingService.PreviewInCurrencyAsync(
            editionId,
            request.Currency,
            request.Type,
            ct
        );

        return amount;
    }
}
