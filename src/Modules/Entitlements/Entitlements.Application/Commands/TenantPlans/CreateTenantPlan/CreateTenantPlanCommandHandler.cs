using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;

// -------------------------------------------------------------------------------------------------------
// CREATE TENANT PLAN
// -------------------------------------------------------------------------------------------------------
/// <summary>
/// Executes the business operations for processing the <see cref="CreateTenantPlan"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateTenantPlanCommandHandler
    : IRequestHandler<CreateTenantPlanCommand, Result<string>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly ITenantFeatureDefinitionRepository _featureDefs;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantPlanCommandHandler(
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

    public async Task<Result<string>> Handle(CreateTenantPlanCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;

        if (await _plans.NameExistsAsync(tenantId, request.Name, null, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.name"] }]
            );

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

        var plan = new TenantPlan
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name.Trim(),
            DisplayNameEn = request.DisplayNameEn?.Trim(),
            DisplayNameAr = request.DisplayNameAr?.Trim(),
            Description = request.Description?.Trim(),
            Tagline = request.Tagline?.Trim(),
            Status = PlanStatus.Draft,
            IsActive = true,
            IsPublic = request.IsPublic,
            BadgeText = request.BadgeText?.Trim(),
            Color = request.Color?.Trim(),
            IconName = request.IconName?.Trim(),
            MaxSubscribers = request.MaxSubscribers,
            MaxUsers = request.MaxUsers == 0 ? -1 : request.MaxUsers,
            AllowMonthly = request.AllowMonthly,
            AllowYearly = request.AllowYearly,
            AllowLifetime = request.AllowLifetime,
            AllowTrial = request.AllowTrial,
            IsSelfServiceEnabled = request.IsSelfServiceEnabled,
            IsContactSalesOnly = request.IsContactSalesOnly,
            TrialDays = Math.Max(0, request.TrialDays),
            GracePeriodDays = Math.Max(0, request.GracePeriodDays),
            FallbackPlanId = fallbackPlanId,
            TierLevel = request.TierLevel,
            SortOrder = request.SortOrder,
            CurrentVersion = 0, // No published version yet
            // NOTE: CreatedAt + CreatedBy set automatically by BaseDbContext.HandleAuditableEntities()
        };

        // Feature assignments (pivot to catalog)
        if (request.Features != null)
        {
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
                plan.Features.Add(
                    new TenantPlanFeature
                    {
                        Id = Guid.NewGuid(),
                        TenantPlanId = plan.Id,
                        TenantFeatureDefinitionId = defId.Value,
                        Value = f.Value.Trim(),
                    }
                );
            }
        }

        // Pricing matrix
        if (request.Prices != null)
        {
            foreach (var p in request.Prices)
            {
                if (!Enum.TryParse<PlanBillingCycle>(p.BillingCycle, true, out var cycle))
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["validation.invalidValue", new { field = "BillingCycle" }]
                    );

                plan.Prices.Add(
                    new TenantPlanPrice
                    {
                        Id = Guid.NewGuid(),
                        TenantPlanId = plan.Id,
                        Currency = p.Currency.Trim().ToUpperInvariant(),
                        BillingCycle = cycle,
                        Amount = p.Amount,
                    }
                );
            }
        }

        await _plans.AddAsync(plan, ct);
        await _uow.SaveChangesAsync(ct);

        return _enc.Encrypt(plan.Id);
    }
}
