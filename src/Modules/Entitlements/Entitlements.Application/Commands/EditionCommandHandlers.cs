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
            IsSystem = false, // User-created editions are never system editions
            IsActive = true,
        };

        // Add initial feature values if provided
        if (request.Features is { Count: > 0 })
        {
            foreach (var featureReq in request.Features)
            {
                var featureId = _idEncryption.Decrypt(featureReq.FeatureId);
                if (featureId == Guid.Empty)
                    continue;

                var feature = await _featureRepo.GetByIdAsync(featureId, ct);
                if (feature == null || feature.IsDeleted)
                    continue;

                edition.Features.Add(
                    new EditionFeature
                    {
                        Id = Guid.NewGuid(),
                        EditionId = edition.Id,
                        FeatureId = featureId,
                        Value = featureReq.Value,
                        IsActive = true,
                    }
                );
            }
        }

        await _editionRepo.AddAsync(edition, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(edition.Id);
    }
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

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var feature = await _featureRepo.GetByIdAsync(featureId, ct);
        if (feature == null || feature.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        // Find existing or create new
        var existing = edition.Features.FirstOrDefault(ef =>
            ef.FeatureId == featureId && !ef.IsDeleted
        );
        if (existing != null)
        {
            // Need tracked entity for update
            var tracked = await _editionRepo.GetByIdAsync(editionId, ct);
            var trackedEdition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
            // Simple approach: update via raw repo
            existing.Value = request.Value;
        }
        else
        {
            edition.Features.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    FeatureId = featureId,
                    Value = request.Value,
                    IsActive = true,
                }
            );
        }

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
