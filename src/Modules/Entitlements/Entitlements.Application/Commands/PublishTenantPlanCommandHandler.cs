using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// PUBLISH TENANT PLAN (Draft â†’ Published + Version Snapshot)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
        // NOTE: ModifiedAt is set automatically by BaseDbContext.HandleAuditableEntities()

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
            // NOTE: CreatedAt is set automatically by BaseDbContext.HandleAuditableEntities()
        };

        plan.Versions.Add(version);

        // NOTE: No _plans.Update() needed — entity is already tracked by EF change tracker
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
