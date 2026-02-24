using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for AssignEditionCommand — creates a base subscription.</summary>
public sealed class AssignEditionCommandHandler : ICommandHandler<AssignEditionCommand, string>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ITenantPermissionManager _permissionManager;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public AssignEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ITenantPermissionManager permissionManager,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _permissionManager = permissionManager;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(AssignEditionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var editionId = _idEncryption.Decrypt(request.EditionId);

        if (tenantId == Guid.Empty || editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");

        // Validate edition exists and is not retired
        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        // Check no existing active base subscription
        var existingBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (existingBase != null)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Tenant already has an active subscription. Use the change endpoint instead."
            );

        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = editionId,
            Type = SubscriptionType.Base,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            IsActive = true,
        };

        await _subscriptionRepo.AddAsync(subscription, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for this tenant
        _featureCache.InvalidateTenant(tenantId);

        // Auto-populate tenant permissions based on edition's enabled modules
        var enabledModules = ExtractEnabledModules(edition);
        if (enabledModules.Count > 0)
        {
            var adminId = _currentUser.Id ?? Guid.Empty;
            await _permissionManager.SyncPermissionsForModulesAsync(
                tenantId,
                enabledModules,
                adminId,
                ct
            );
        }

        return _idEncryption.Encrypt(subscription.Id);
    }

    /// <summary>Extract module names from enabled Boolean features (*.Enabled = "true").</summary>
    internal static List<string> ExtractEnabledModules(Edition edition)
    {
        var modules = new List<string>();
        foreach (var ef in edition.Features.Where(f => !f.IsDeleted))
        {
            if (
                ef.Feature != null
                && ef.Feature.Name.EndsWith(".Enabled", StringComparison.OrdinalIgnoreCase)
                && ef.Value.Equals("true", StringComparison.OrdinalIgnoreCase)
            )
            {
                var moduleName = ef.Feature.Name[..^8]; // Remove ".Enabled"
                modules.Add(moduleName);
            }
        }

        return modules;
    }
}

/// <summary>Handler for ChangeEditionCommand — swaps the base edition.</summary>
public sealed class ChangeEditionCommandHandler : ICommandHandler<ChangeEditionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ITenantPermissionManager _permissionManager;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ChangeEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ITenantPermissionManager permissionManager,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _permissionManager = permissionManager;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ChangeEditionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var newEditionId = _idEncryption.Decrypt(request.NewEditionId);

        if (tenantId == Guid.Empty || newEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");

        // Validate new edition
        var newEdition = await _editionRepo.GetByIdAsync(newEditionId, ct);
        if (newEdition == null || newEdition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (newEdition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        // Find current base subscription
        var currentBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (currentBase == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Tenant has no active subscription. Use the assign endpoint first."
            );

        if (currentBase.EditionId == newEditionId)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Tenant is already on this edition."
            );

        // Cancel old subscription and create new one
        var trackedOld = await _subscriptionRepo.GetByIdAsync(currentBase.Id, ct);
        if (trackedOld != null)
        {
            trackedOld.Status = SubscriptionStatus.Canceled;
            trackedOld.EndDate = DateTime.UtcNow;
        }

        var newSubscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = newEditionId,
            Type = SubscriptionType.Base,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            IsActive = true,
        };

        await _subscriptionRepo.AddAsync(newSubscription, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache
        _featureCache.InvalidateTenant(tenantId);

        // Re-sync tenant permissions for the new edition's enabled modules
        var enabledModules = AssignEditionCommandHandler.ExtractEnabledModules(newEdition);
        if (enabledModules.Count > 0)
        {
            var adminId = _currentUser.Id ?? Guid.Empty;
            await _permissionManager.SyncPermissionsForModulesAsync(
                tenantId,
                enabledModules,
                adminId,
                ct
            );
        }

        return Result.Success();
    }
}

/// <summary>Handler for RevokeSubscriptionCommand — cancels a subscription.</summary>
public sealed class RevokeSubscriptionCommandHandler : ICommandHandler<RevokeSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public RevokeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
    }

    public async Task<Result> Handle(RevokeSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.SubscriptionId);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Subscription is already canceled."
            );

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.EndDate = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for the tenant
        _featureCache.InvalidateTenant(subscription.TenantId);

        return Result.Success();
    }
}
