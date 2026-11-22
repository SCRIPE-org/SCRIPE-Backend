using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteTenantPlanPromotion"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteTenantPlanPromotionCommandHandler
    : IRequestHandler<DeleteTenantPlanPromotionCommand, Result>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public DeleteTenantPlanPromotionCommandHandler(
        ITenantPlanPromotionRepository promos,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer l
    )
    {
        _promos = promos;
        _enc = enc;
        _uow = uow;
        _l = l;
    }

    public async Task<Result> Handle(DeleteTenantPlanPromotionCommand request, CancellationToken ct)
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var promo = await _promos.GetByIdAsync(id, ct);
        if (promo == null || promo.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        _promos.Delete(promo);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
