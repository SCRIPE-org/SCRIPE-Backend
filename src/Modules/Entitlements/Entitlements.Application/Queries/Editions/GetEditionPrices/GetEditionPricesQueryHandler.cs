using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Editions.GetEditionPrices;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Editions.GetEditionPrices;

/// <summary>
/// Executes read operations to resolve the <see cref="GetEditionPrices"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetEditionPricesQueryHandler
    : IRequestHandler<GetEditionPricesQuery, Result<EditionPriceListResponse>>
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
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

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
