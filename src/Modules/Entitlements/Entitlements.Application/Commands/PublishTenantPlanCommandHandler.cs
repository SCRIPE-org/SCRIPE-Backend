using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// ──────────────────────────────────────────────────────────────────────────
// PUBLISH TENANT PLAN (Draft → Published + Version Snapshot)
//
// Refactored to avoid collection navigation (.Versions, .Features, .Prices)
// which triggers the soft-delete interceptor and causes
// DbUpdateConcurrencyException on Oracle.
//
// Pattern:
// 1. Load plan WITHOUT eager-loading child collections
// 2. Archive old published versions via repository method
// 3. Read features/prices with AsNoTracking for JSON snapshot
// 4. Add new version via DbSet
// 5. Save all in one transaction
// ──────────────────────────────────────────────────────────────────────────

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

        // Load plan WITHOUT eager-loading child collections
        var plan = await _plans.GetByIdAsync(id, ct);
        if (plan == null || plan.IsDeleted || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Only Draft or Published plans can be published
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(ErrorCodes.ValidationFailed,
                "Archived plans cannot be re-published.");

        // Archive previous published versions via repository (direct query, no collection nav)
        await _plans.ArchivePublishedVersionsAsync(id, ct);

        // Increment version
        plan.CurrentVersion++;
        plan.Status = PlanStatus.Published;
        // NOTE: ModifiedAt is set automatically by BaseDbContext.HandleAuditableEntities()

        // Read features and prices with AsNoTracking for JSON snapshot
        var features = await _plans.GetFeaturesForSnapshotAsync(id, ct);
        var prices = await _plans.GetPricesForSnapshotAsync(id, ct);

        var featureSnapshot = features.Select(f => new
        {
            featureDefinitionId = f.TenantFeatureDefinitionId,
            value = f.Value,
        }).ToList();

        var pricingSnapshot = prices.Select(p => new
        {
            currency = p.Currency,
            billingCycle = p.BillingCycle.ToString(),
            amount = p.Amount,
        }).ToList();

        // Create immutable version snapshot and add via DbSet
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
            // NOTE: CreatedAt is set automatically by BaseDbContext.HandleAuditableEntities()
        };

        await _plans.AddVersionAsync(version, ct);

        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
