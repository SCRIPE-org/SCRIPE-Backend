using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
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
public sealed class CreateTenantPlanCommandHandler : IRequestHandler<CreateTenantPlanCommand, Result<string>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantPlanCommandHandler(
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

    public async Task<Result<string>> Handle(CreateTenantPlanCommand request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);

        if (await _plans.NameExistsAsync(tenantId, request.Name, null, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.name"] }]);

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
            FallbackPlanId = request.FallbackPlanId != null ? _enc.Decrypt(request.FallbackPlanId) : null,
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

        // Pricing matrix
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

        await _plans.AddAsync(plan, ct);
        await _uow.SaveChangesAsync(ct);

        return _enc.Encrypt(plan.Id);
    }
}
