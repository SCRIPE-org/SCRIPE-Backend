using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for SetFeatureOverrideCommand — upserts a tenant feature override.</summary>
public sealed class SetFeatureOverrideCommandHandler
    : ICommandHandler<SetFeatureOverrideCommand, string>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public SetFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _overrideRepo = overrideRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(
        SetFeatureOverrideCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);

        if (tenantId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        // Validate feature exists
        var feature = await _featureRepo.GetByIdAsync(featureId, ct);
        if (feature == null || feature.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        // Validate value against feature type
        var validationError = ValidateValue(request.Value, feature.ValueType);
        if (validationError != null)
            return Error.Validation(ErrorCodes.ValidationFailed, validationError);

        // Check for existing override (upsert)
        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(tenantId, featureId, ct);
        if (existing != null)
        {
            // Update existing — need tracked entity
            var tracked = await _overrideRepo.GetByIdAsync(existing.Id, ct);
            if (tracked != null)
            {
                tracked.Value = request.Value;
                tracked.Reason = request.Reason;
            }

            await _unitOfWork.SaveChangesAsync(ct);
            _featureCache.InvalidateTenant(tenantId);

            return _idEncryption.Encrypt(existing.Id);
        }

        // Create new override
        var newOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = featureId,
            Value = request.Value,
            Reason = request.Reason,
            IsActive = true,
        };

        await _overrideRepo.AddAsync(newOverride, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _featureCache.InvalidateTenant(tenantId);

        return _idEncryption.Encrypt(newOverride.Id);
    }

    private static string? ValidateValue(string value, FeatureValueType valueType)
    {
        return valueType switch
        {
            FeatureValueType.Boolean when value is not ("true" or "false") =>
                "Boolean values must be 'true' or 'false'.",
            FeatureValueType.Numeric when !int.TryParse(value, out _) =>
                "Numeric values must be valid integers.",
            _ => null,
        };
    }
}

/// <summary>Handler for RemoveFeatureOverrideCommand.</summary>
public sealed class RemoveFeatureOverrideCommandHandler
    : ICommandHandler<RemoveFeatureOverrideCommand>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public RemoveFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _overrideRepo = overrideRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
    }

    public async Task<Result> Handle(RemoveFeatureOverrideCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);

        if (tenantId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(tenantId, featureId, ct);
        if (existing == null)
            return Error.NotFound(ErrorCodes.NotFound, "Override not found.");

        // Soft delete via tracked entity
        var tracked = await _overrideRepo.GetByIdAsync(existing.Id, ct);
        if (tracked != null)
        {
            tracked.IsDeleted = true;
            tracked.DeletedAt = DateTime.UtcNow;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        return Result.Success();
    }
}
