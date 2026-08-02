using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// DELETE TENANT PLAN
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
/// <summary>
/// Executes the business operations for processing the <see cref="DeleteTenantPlan"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteTenantPlanCommandHandler : IRequestHandler<DeleteTenantPlanCommand, Result>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public DeleteTenantPlanCommandHandler(
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteTenantPlanCommand request, CancellationToken ct)
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedId is null || decryptedId == Guid.Empty ||
            decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid plan or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var plan = await _plans.GetByIdAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block deletion if there are active subscribers
        var activeCount = await _plans.CountActiveSubscribersAsync(id, ct);
        if (activeCount > 0)
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["entity.cannotDelete", new { entity = _l["entities.plan"] }]);

        _plans.Delete(plan);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
