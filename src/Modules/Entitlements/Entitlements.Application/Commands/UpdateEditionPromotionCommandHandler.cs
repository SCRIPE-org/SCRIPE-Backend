using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// UPDATE PROMOTION HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class UpdateEditionPromotionCommandHandler
    : ICommandHandler<UpdateEditionPromotionCommand>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionPromotionCommandHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionPromotionCommand request, CancellationToken ct)
    {
        var promoId = _idEncryption.Decrypt(request.PromotionId);
        if (promoId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion ID.");

        var promo = await _promoRepo.GetByIdAsync(promoId, ct);
        if (promo == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        if (request.Name != null)
            promo.Name = request.Name;
        if (request.Description != null)
            promo.Description = request.Description;
        if (request.IsActive.HasValue)
            promo.IsActive = request.IsActive.Value;
        if (request.ValidUntil.HasValue)
            promo.ValidUntil = request.ValidUntil;
        if (request.MaxRedemptions.HasValue)
            promo.MaxRedemptions = request.MaxRedemptions;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
