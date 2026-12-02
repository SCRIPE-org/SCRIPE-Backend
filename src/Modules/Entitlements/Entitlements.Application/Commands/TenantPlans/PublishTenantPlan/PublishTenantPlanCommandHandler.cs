using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;

/// <summary>
/// Executes the business operations for processing the <see cref="PublishTenantPlan"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class PublishTenantPlanCommandHandler
    : IRequestHandler<PublishTenantPlanCommand, Result>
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
        ILocalizer localizer
    )
    {
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(PublishTenantPlanCommand request, CancellationToken ct)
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

        // Load plan WITHOUT eager-loading child collections
        var plan = await _plans.GetByIdAsync(id, ct);
        if (plan == null || plan.IsDeleted || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Only Draft or Published plans can be published
        if (plan.Status == PlanStatus.Archived)
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                "Archived plans cannot be re-published."
            );

        // Archive previous published versions via repository (direct query, no collection nav)
        await _plans.ArchivePublishedVersionsAsync(id, ct);

        // Increment version
        plan.CurrentVersion++;
        plan.Status = PlanStatus.Published;
        // NOTE: ModifiedAt is set automatically by BaseDbContext.HandleAuditableEntities()

        // Read features and prices with AsNoTracking for JSON snapshot
        var features = await _plans.GetFeaturesForSnapshotAsync(id, ct);
        var prices = await _plans.GetPricesForSnapshotAsync(id, ct);

        var featureSnapshot = features
            .Select(f => new { featureDefinitionId = f.TenantFeatureDefinitionId, value = f.Value })
            .ToList();

        var pricingSnapshot = prices
            .Select(p => new
            {
                currency = p.Currency,
                billingCycle = p.BillingCycle.ToString(),
                amount = p.Amount,
            })
            .ToList();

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
