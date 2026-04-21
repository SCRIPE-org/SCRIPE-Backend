using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SET EDITION PRICES HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Batch set prices for an edition. Replaces all existing prices for the edition
/// with the provided set (upsert matching, delete unmentioned).
/// </summary>
public sealed class SetEditionPricesCommandHandler : ICommandHandler<SetEditionPricesCommand>
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<SetEditionPricesCommandHandler> _logger;

    public SetEditionPricesCommandHandler(
        IEditionPriceRepository priceRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<SetEditionPricesCommandHandler> logger
    )
    {
        _priceRepo = priceRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(SetEditionPricesCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // Validate: no duplicate (currency, cycle) pairs
        var duplicates = request
            .Prices.GroupBy(p => (p.Currency, p.BillingCycle))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Currency}/{g.Key.BillingCycle}")
            .ToList();

        if (duplicates.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Duplicate price entries: {string.Join(", ", duplicates)}"
            );

        // Validate: no negative amounts
        var negatives = request.Prices.Where(p => p.Amount < 0).ToList();
        if (negatives.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Price amounts cannot be negative."
            );

        // Delete existing prices and insert new set
        await _priceRepo.DeleteByEditionAsync(editionId, ct);

        foreach (var entry in request.Prices)
        {
            var price = new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = editionId,
                Currency = entry.Currency,
                BillingCycle = entry.BillingCycle,
                Amount = entry.Amount,
            };
            await _priceRepo.UpsertAsync(price, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Set {Count} prices for edition {EditionId} ({EditionName})",
            request.Prices.Count,
            editionId,
            edition.Name
        );

        return Result.Success();
    }
}
