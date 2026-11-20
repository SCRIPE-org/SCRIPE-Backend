using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteEditionPromotion"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteEditionPromotionCommandHandler
    : IRequestHandler<DeleteEditionPromotionCommand, Result>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IEditionRepository? _editionRepo;

    public DeleteEditionPromotionCommandHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        IEditionRepository? editionRepo = null
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _editionRepo = editionRepo;
    }

    public async Task<Result> Handle(DeleteEditionPromotionCommand request, CancellationToken ct)
    {
        var decryptedPromoId = _idEncryption.TryDecrypt(request.PromotionId);
        if (decryptedPromoId is null || decryptedPromoId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion ID.");
        var promoId = decryptedPromoId.Value;

        if (_editionRepo is not null)
        {
            var promo = await _promoRepo.GetByIdAsync(promoId, ct);
            if (promo is not null)
            {
                var edition = await _editionRepo.GetByIdAsync(promo.EditionId, ct);
                if (edition is { IsInternal: true })
                    return InternalProtectionGuard.ForbiddenEdition(_l);
            }
        }

        await _promoRepo.DeleteAsync(promoId, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
