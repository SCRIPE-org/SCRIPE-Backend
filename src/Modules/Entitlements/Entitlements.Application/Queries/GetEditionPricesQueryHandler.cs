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
// GET EDITION PRICES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetEditionPricesQueryHandler
    : IQueryHandler<GetEditionPricesQuery, EditionPriceListResponse>
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionPricesQueryHandler(
        IEditionPriceRepository priceRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _priceRepo = priceRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<EditionPriceListResponse>> Handle(
        GetEditionPricesQuery request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Edition not found.");

        var prices = await _priceRepo.GetByEditionAsync(editionId, ct);

        var response = new EditionPriceListResponse(
            EditionId: _idEncryption.Encrypt(editionId),
            EditionName: edition.Name,
            Prices: prices
                .Select(p => new EditionPriceResponse(
                    EditionId: _idEncryption.Encrypt(p.EditionId),
                    Currency: p.Currency.ToString(),
                    BillingCycle: p.BillingCycle.ToString(),
                    Amount: p.Amount
                ))
                .ToList()
        );

        return response;
    }
}
