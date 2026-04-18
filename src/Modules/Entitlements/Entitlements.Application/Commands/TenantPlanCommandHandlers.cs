using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// CREATE TENANT PLAN
// ──────────────────────────────────────────────────────────────────

public sealed class CreateTenantPlanCommandHandler : ICommandHandler<CreateTenantPlanCommand, string>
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
            CreatedAt = DateTime.UtcNow,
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

// ──────────────────────────────────────────────────────────────────
// UPDATE TENANT PLAN
// ──────────────────────────────────────────────────────────────────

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
        plan.ModifiedAt = DateTime.UtcNow;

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

        _plans.Update(plan);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ──────────────────────────────────────────────────────────────────
// DELETE TENANT PLAN
// ──────────────────────────────────────────────────────────────────

public sealed class DeleteTenantPlanCommandHandler : ICommandHandler<DeleteTenantPlanCommand>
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
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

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

// ──────────────────────────────────────────────────────────────────
// PUBLISH TENANT PLAN (Draft → Published + Version Snapshot)
// ──────────────────────────────────────────────────────────────────

public sealed class PublishTenantPlanCommandHandler : ICommandHandler<PublishTenantPlanCommand>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public PublishTenantPlanCommandHandler(
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(PublishTenantPlanCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var plan = await _plans.GetWithFeaturesAndPricesAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Only Draft or Published plans can be published
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(ErrorCodes.ValidationFailed,
                "Archived plans cannot be re-published.");

        // Archive previous published version(s)
        foreach (var v in plan.Versions.Where(v => v.Status == PlanVersionStatus.Published))
        {
            v.Status = PlanVersionStatus.Archived;
            v.ArchivedAt = DateTime.UtcNow;
        }

        // Increment version
        plan.CurrentVersion++;
        plan.Status = PlanStatus.Published;
        plan.ModifiedAt = DateTime.UtcNow;

        // Create immutable version snapshot
        var featureSnapshot = plan.Features.Select(f => new
        {
            featureDefinitionId = f.TenantFeatureDefinitionId,
            value = f.Value,
        }).ToList();

        var pricingSnapshot = plan.Prices.Select(p => new
        {
            currency = p.Currency,
            billingCycle = p.BillingCycle.ToString(),
            amount = p.Amount,
        }).ToList();

        var version = new TenantPlanVersion
        {
            Id = Guid.NewGuid(),
            TenantPlanId = plan.Id,
            VersionNumber = plan.CurrentVersion,
            ChangeNotes = request.ChangeNotes?.Trim(),
            FeatureValuesJson = JsonSerializer.Serialize(featureSnapshot),
            PricingSnapshotJson = JsonSerializer.Serialize(pricingSnapshot),
            Status = PlanVersionStatus.Published,
            PublishedAt = DateTime.UtcNow,
            PublishedBy = _currentUser.Id,
            CreatedAt = DateTime.UtcNow,
        };

        plan.Versions.Add(version);

        _plans.Update(plan);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ──────────────────────────────────────────────────────────────────
// ARCHIVE TENANT PLAN (Published → Archived)
// ──────────────────────────────────────────────────────────────────

public sealed class ArchiveTenantPlanCommandHandler : ICommandHandler<ArchiveTenantPlanCommand>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public ArchiveTenantPlanCommandHandler(
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer)
    {
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(ArchiveTenantPlanCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var plan = await _plans.GetByIdAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Only Published or Draft plans can be archived
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(ErrorCodes.ValidationFailed,
                "Plan is already archived.");

        plan.Status = PlanStatus.Archived;
        plan.IsRetired = true;
        plan.IsActive = false;
        plan.ModifiedAt = DateTime.UtcNow;

        _plans.Update(plan);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
