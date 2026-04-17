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

        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var cycle))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "BillingCycle" }]);

        var plan = new TenantPlan
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price,
            Currency = request.Currency.ToUpperInvariant(),
            BillingCycle = cycle,
            IsActive = true,
            IsPublic = request.IsPublic,
            TrialDays = Math.Max(0, request.TrialDays),
            MaxUsers = request.MaxUsers == 0 ? -1 : request.MaxUsers,
            SortOrder = request.SortOrder,
            CreatedAt = DateTime.UtcNow,
        };

        if (request.Features != null)
        {
            foreach (var f in request.Features)
            {
                if (!Enum.TryParse<FeatureValueType>(f.ValueType, true, out var valueType))
                    return Error.Validation(ErrorCodes.ValidationFailed,
                        _l["validation.invalidValue", new { field = f.Key }]);

                plan.Features.Add(new TenantPlanFeature
                {
                    Id = Guid.NewGuid(),
                    TenantPlanId = plan.Id,
                    Key = f.Key.Trim(),
                    Value = f.Value.Trim(),
                    ValueType = valueType,
                    DisplayName = f.DisplayName?.Trim(),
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

        if (await _plans.NameExistsAsync(tenantId, request.Name, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.name"] }]);

        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var cycle))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "BillingCycle" }]);

        plan.Name = request.Name.Trim();
        plan.Description = request.Description?.Trim();
        plan.Price = request.Price;
        plan.Currency = request.Currency.ToUpperInvariant();
        plan.BillingCycle = cycle;
        plan.IsActive = request.IsActive;
        plan.IsPublic = request.IsPublic;
        plan.TrialDays = Math.Max(0, request.TrialDays);
        plan.MaxUsers = request.MaxUsers == 0 ? -1 : request.MaxUsers;
        plan.SortOrder = request.SortOrder;
        plan.ModifiedAt = DateTime.UtcNow;

        // Full replace of feature list (simpler than diffing — plans are small)
        plan.Features.Clear();
        if (request.Features != null)
        {
            foreach (var f in request.Features)
            {
                if (!Enum.TryParse<FeatureValueType>(f.ValueType, true, out var valueType))
                    return Error.Validation(ErrorCodes.ValidationFailed,
                        _l["validation.invalidValue", new { field = f.Key }]);

                plan.Features.Add(new TenantPlanFeature
                {
                    Id = Guid.NewGuid(),
                    TenantPlanId = plan.Id,
                    Key = f.Key.Trim(),
                    Value = f.Value.Trim(),
                    ValueType = valueType,
                    DisplayName = f.DisplayName?.Trim(),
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
