using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlans.UpdateTenantPlan;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateTenantPlan"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateTenantPlanCommandHandler
    : IRequestHandler<UpdateTenantPlanCommand, Result>
{
    private readonly ITenantPlanRepository _plans;
    private readonly ITenantFeatureDefinitionRepository _featureDefs;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public UpdateTenantPlanCommandHandler(
        ITenantPlanRepository plans,
        ITenantFeatureDefinitionRepository featureDefs,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _featureDefs = featureDefs;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateTenantPlanCommand request, CancellationToken ct)
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid plan or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        // Load plan WITHOUT eager-loading child collections (we manage them via repo)
        var plan = await _plans.GetByIdAsync(id, ct);
        if (plan == null || plan.IsDeleted || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block updates on Archived plans
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                _l["validation.archivedCannotModify"]
            );

        if (await _plans.NameExistsAsync(tenantId, request.Name, id, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.name"] }]
            );

        // ── Update scalar fields ──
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
        Guid? fallbackPlanId = null;
        if (request.FallbackPlanId != null)
        {
            var decryptedFallbackPlanId = _enc.TryDecrypt(request.FallbackPlanId);
            if (decryptedFallbackPlanId is null || decryptedFallbackPlanId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid fallback plan ID.");
            var fallbackPlan = await _plans.GetByIdAsync(decryptedFallbackPlanId.Value, ct);
            if (fallbackPlan == null || fallbackPlan.TenantId != tenantId)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fallback plan"));
            fallbackPlanId = decryptedFallbackPlanId.Value;
        }
        plan.FallbackPlanId = fallbackPlanId;
        plan.TierLevel = request.TierLevel;
        plan.SortOrder = request.SortOrder;
        // NOTE: ModifiedAt is set automatically by BaseDbContext.HandleAuditableEntities()

        // ── Replace features via repository-level soft-delete ──
        if (request.Features != null)
        {
            // Soft-delete existing features (explicit IsDeleted = true, no collection.Clear())
            await _plans.SoftDeleteFeaturesAsync(id, ct);

            // Add new feature assignments directly via DbSet
            foreach (var f in request.Features)
            {
                var defId = _enc.TryDecrypt(f.FeatureDefinitionId);
                if (defId is null || defId == Guid.Empty)
                    continue;
                // Reference-reassignment guard: defId must resolve to a real feature
                // definition owned by THIS tenant, or a foreign/nonexistent id would be
                // silently linked into this tenant's plan (F-25).
                var def = await _featureDefs.GetByIdAsync(defId.Value, ct);
                if (def == null || def.TenantId != tenantId)
                    continue;
                await _plans.AddFeatureAsync(
                    new TenantPlanFeature
                    {
                        Id = Guid.NewGuid(),
                        TenantPlanId = id,
                        TenantFeatureDefinitionId = defId.Value,
                        Value = f.Value.Trim(),
                    },
                    ct
                );
            }
        }

        // ── Replace pricing via repository-level soft-delete ──
        if (request.Prices != null)
        {
            // Soft-delete existing prices (explicit IsDeleted = true, no collection.Clear())
            await _plans.SoftDeletePricesAsync(id, ct);

            // Add new price entries directly via DbSet
            foreach (var p in request.Prices)
            {
                if (!Enum.TryParse<PlanBillingCycle>(p.BillingCycle, true, out var cycle))
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["validation.invalidValue", new { field = "BillingCycle" }]
                    );

                await _plans.AddPriceAsync(
                    new TenantPlanPrice
                    {
                        Id = Guid.NewGuid(),
                        TenantPlanId = id,
                        Currency = p.Currency.Trim().ToUpperInvariant(),
                        BillingCycle = cycle,
                        Amount = p.Amount,
                    },
                    ct
                );
            }
        }

        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
