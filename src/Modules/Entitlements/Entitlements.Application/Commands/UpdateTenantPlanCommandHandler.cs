// System.Text.Json removed — not used in this handler
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// UPDATE TENANT PLAN
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

public sealed class UpdateTenantPlanCommandHandler : ICommandHandler<UpdateTenantPlanCommand>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public UpdateTenantPlanCommandHandler(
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

    public async Task<Result> Handle(UpdateTenantPlanCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var plan = await _plans.GetWithFeaturesAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block updates on Archived plans
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(ErrorCodes.ValidationFailed,
                _l["validation.archivedCannotModify"]);

        if (await _plans.NameExistsAsync(tenantId, request.Name, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.name"] }]);

        plan.Name = request.Name.Trim();
        plan.DisplayNameEn = request.DisplayNameEn?.Trim();
        plan.DisplayNameAr = request.DisplayNameAr?.Trim();
        plan.Description = request.Description?.Trim();
        plan.Tagline = request.Tagline?.Trim();
        plan.IsActive = request.IsActive;
        plan.IsPublic = request.IsPublic;
        plan.BadgeText = request.BadgeText?.Trim();
        plan.Color = request.Color?.Trim();
        plan.IconName = request.IconName?.Trim();
        plan.MaxSubscribers = request.MaxSubscribers;
        plan.MaxUsers = request.MaxUsers == 0 ? -1 : request.MaxUsers;
        plan.AllowMonthly = request.AllowMonthly;
        plan.AllowYearly = request.AllowYearly;
        plan.AllowLifetime = request.AllowLifetime;
        plan.AllowTrial = request.AllowTrial;
        plan.IsSelfServiceEnabled = request.IsSelfServiceEnabled;
        plan.IsContactSalesOnly = request.IsContactSalesOnly;
        plan.TrialDays = Math.Max(0, request.TrialDays);
        plan.GracePeriodDays = Math.Max(0, request.GracePeriodDays);
        plan.FallbackPlanId = request.FallbackPlanId != null ? _enc.Decrypt(request.FallbackPlanId) : null;
        plan.TierLevel = request.TierLevel;
        plan.SortOrder = request.SortOrder;
        // NOTE: ModifiedAt is set automatically by BaseDbContext.HandleAuditableEntities()

        // Full replace of feature list
        plan.Features.Clear();
        if (request.Features != null)
        {
            foreach (var f in request.Features)
            {
                var defId = _enc.Decrypt(f.FeatureDefinitionId);
                plan.Features.Add(new TenantPlanFeature
                {
                    Id = Guid.NewGuid(),
                    TenantPlanId = plan.Id,
                    TenantFeatureDefinitionId = defId,
                    Value = f.Value.Trim(),
                });
            }
        }

        // Full replace of pricing matrix
        plan.Prices.Clear();
        if (request.Prices != null)
        {
            foreach (var p in request.Prices)
            {
                if (!Enum.TryParse<PlanBillingCycle>(p.BillingCycle, true, out var cycle))
                    return Error.Validation(ErrorCodes.ValidationFailed,
                        _l["validation.invalidValue", new { field = "BillingCycle" }]);

                plan.Prices.Add(new TenantPlanPrice
                {
                    Id = Guid.NewGuid(),
                    TenantPlanId = plan.Id,
                    Currency = p.Currency.Trim().ToUpperInvariant(),
                    BillingCycle = cycle,
                    Amount = p.Amount,
                });
            }
        }

        // NOTE: No _plans.Update() needed — entity is already tracked by EF change tracker
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
