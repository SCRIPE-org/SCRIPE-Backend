using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for CreateEditionCommand.</summary>
public sealed class CreateEditionCommandHandler : ICommandHandler<CreateEditionCommand, string>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateEditionCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateEditionCommand request, CancellationToken ct)
    {
        if (await _editionRepo.NameExistsAsync(request.Name, null, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition"));

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            DisplayNameEn = request.DisplayNameEn,
            DisplayNameAr = request.DisplayNameAr,
            Description = request.Description,
            IsSystem = false,
            IsActive = true,
        };

        // Auto-initialize ALL features with disabled/zero defaults.
        // Every edition starts with everything OFF — admin must explicitly enable what they want.
        var allFeatures = await _featureRepo.GetAllActiveAsync(ct);

        // Build a lookup of explicit overrides from request
        var overrides = new Dictionary<Guid, string>();
        if (request.Features is { Count: > 0 })
        {
            foreach (var featureReq in request.Features)
            {
                var featureId = _idEncryption.Decrypt(featureReq.FeatureId);
                if (featureId != Guid.Empty)
                    overrides[featureId] = featureReq.Value;
            }
        }

        foreach (var feature in allFeatures)
        {
            // Use the explicit override if provided, otherwise use the "disabled" default
            var value = overrides.TryGetValue(feature.Id, out var overrideValue)
                ? overrideValue
                : GetDisabledDefault(feature.ValueType);

            edition.Features.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = edition.Id,
                    FeatureId = feature.Id,
                    Value = value,
                    IsActive = true,
                }
            );
        }

        await _editionRepo.AddAsync(edition, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(edition.Id);
    }

    /// <summary>
    /// Returns the "disabled" default for each value type:
    /// Boolean → "false", Numeric → "0", String → ""
    /// </summary>
    private static string GetDisabledDefault(FeatureValueType type) =>
        type switch
        {
            FeatureValueType.Boolean => "false",
            FeatureValueType.Numeric => "0",
            _ => "",
        };
}

/// <summary>Handler for UpdateEditionCommand.</summary>
public sealed class UpdateEditionCommandHandler : ICommandHandler<UpdateEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (await _editionRepo.NameExistsAsync(request.Name, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition"));

        edition.Name = request.Name;
        edition.DisplayNameEn = request.DisplayNameEn;
        edition.DisplayNameAr = request.DisplayNameAr;
        edition.Description = request.Description;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>Handler for SetEditionFeatureCommand.</summary>
public sealed class SetEditionFeatureCommandHandler : ICommandHandler<SetEditionFeatureCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public SetEditionFeatureCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
    }

    public async Task<Result> Handle(SetEditionFeatureCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);
        if (editionId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition or feature ID.");

        var editionExists = await _editionRepo.ExistsAsync(e => e.Id == editionId, ct);
        if (!editionExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var featureExists = await _featureRepo.ExistsAsync(f => f.Id == featureId, ct);
        if (!featureExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        await _editionRepo.UpsertFeatureValueAsync(editionId, featureId, request.Value, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for all tenants on this edition
        _featureCache.InvalidateAll();

        return Result.Success();
    }
}

/// <summary>Handler for DeleteEditionCommand.</summary>
public sealed class DeleteEditionCommandHandler : ICommandHandler<DeleteEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteEditionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        edition.IsDeleted = true;
        edition.DeletedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>Handler for AttachBundleToEditionCommand.</summary>
public sealed class AttachBundleToEditionCommandHandler
    : ICommandHandler<AttachBundleToEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IBundleRepository _bundleRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public AttachBundleToEditionCommandHandler(
        IEditionRepository editionRepo,
        IBundleRepository bundleRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _bundleRepo = bundleRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(AttachBundleToEditionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var bundleId = _idEncryption.Decrypt(request.BundleId);
        if (editionId == Guid.Empty || bundleId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition or bundle ID.");

        var edition = await _editionRepo.GetWithBundlesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var bundle = await _bundleRepo.GetByIdAsync(bundleId, ct);
        if (bundle == null || bundle.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("bundle"));

        // Check if already attached
        if (edition.Bundles.Any(eb => eb.BundleId == bundleId && !eb.IsDeleted))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Bundle is already attached to this edition."
            );

        // Re-load tracked for mutation
        var trackedEdition = await _editionRepo.GetByIdAsync(editionId, ct);
        trackedEdition!.Bundles.Add(
            new EditionBundle
            {
                Id = Guid.NewGuid(),
                EditionId = editionId,
                BundleId = bundleId,
                IsActive = true,
            }
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>Handler for DetachBundleFromEditionCommand.</summary>
public sealed class DetachBundleFromEditionCommandHandler
    : ICommandHandler<DetachBundleFromEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DetachBundleFromEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DetachBundleFromEditionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var bundleId = _idEncryption.Decrypt(request.BundleId);
        if (editionId == Guid.Empty || bundleId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition or bundle ID.");

        // Load tracked so we can modify
        var edition = await _editionRepo.GetWithBundlesTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var editionBundle = edition.Bundles.FirstOrDefault(eb =>
            eb.BundleId == bundleId && !eb.IsDeleted
        );
        if (editionBundle == null)
            return Error.NotFound(ErrorCodes.NotFound, "Bundle is not attached to this edition.");

        editionBundle.IsDeleted = true;
        editionBundle.DeletedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
