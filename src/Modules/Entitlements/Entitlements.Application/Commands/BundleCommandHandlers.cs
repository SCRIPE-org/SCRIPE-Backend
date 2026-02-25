using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for CreateBundleCommand.</summary>
public sealed class CreateBundleCommandHandler(
    IBundleRepository bundleRepo,
    IIdEncryptionService idEncryption,
    IEntitlementsUnitOfWork unitOfWork,
    ILocalizer l
) : ICommandHandler<CreateBundleCommand, string>
{
    public async Task<Result<string>> Handle(CreateBundleCommand request, CancellationToken ct)
    {
        if (await bundleRepo.NameExistsAsync(request.Name, ct: ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, l.AlreadyExists("bundle"));

        var bundle = new Bundle
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            DisplayNameEn = request.DisplayNameEn,
            DisplayNameAr = request.DisplayNameAr,
            Description = request.Description,
            Scope = "system",
            IsSystem = false,
            IsActive = true,
        };

        // Add permission rules
        if (request.PermissionRules is { Count: > 0 })
        {
            foreach (var rule in request.PermissionRules)
            {
                bundle.PermissionRules.Add(
                    new BundlePermissionRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        PermissionCode = rule.PermissionCode,
                        Mode = rule.Mode,
                        IsActive = true,
                    }
                );
            }
        }

        // Add feature rules
        if (request.FeatureRules is { Count: > 0 })
        {
            foreach (var rule in request.FeatureRules)
            {
                bundle.FeatureRules.Add(
                    new BundleFeatureRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        FeatureName = rule.FeatureName,
                        Value = rule.Value,
                        IsActive = true,
                    }
                );
            }
        }

        await bundleRepo.AddAsync(bundle, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return idEncryption.Encrypt(bundle.Id);
    }
}

/// <summary>Handler for UpdateBundleCommand.</summary>
public sealed class UpdateBundleCommandHandler(
    IBundleRepository bundleRepo,
    IIdEncryptionService idEncryption,
    IEntitlementsUnitOfWork unitOfWork,
    ILocalizer l
) : ICommandHandler<UpdateBundleCommand>
{
    public async Task<Result> Handle(UpdateBundleCommand request, CancellationToken ct)
    {
        var id = idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                l["entity.invalidId", new { entity = l.Entity("bundle") }]
            );

        var bundle = await bundleRepo.GetByIdAsync(id, ct);

        if (bundle is null || bundle.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("bundle"));

        if (bundle.IsSystem)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                l["System bundles cannot be modified."]
            );

        bundle.DisplayNameEn = request.DisplayNameEn ?? bundle.DisplayNameEn;
        bundle.DisplayNameAr = request.DisplayNameAr ?? bundle.DisplayNameAr;
        bundle.Description = request.Description ?? bundle.Description;

        // Replace permission rules if provided.
        // IMPORTANT: We physically delete old rules via EF Remove (not soft-delete)
        // because a UNIQUE index on {BundleId, PermissionCode} prevents having
        // both a soft-deleted and a new row with the same key combination.
        if (request.PermissionRules is not null)
        {
            var oldPermRules = bundle.PermissionRules.ToList();
            foreach (var rule in oldPermRules)
                bundleRepo.HardDeleteRule(rule);
            bundle.PermissionRules.Clear();

            foreach (var rule in request.PermissionRules)
            {
                bundle.PermissionRules.Add(
                    new BundlePermissionRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        PermissionCode = rule.PermissionCode,
                        Mode = rule.Mode,
                        IsActive = true,
                    }
                );
            }
        }

        // Replace feature rules if provided (same UNIQUE index issue on {BundleId, FeatureName}).
        if (request.FeatureRules is not null)
        {
            var oldFeatRules = bundle.FeatureRules.ToList();
            foreach (var rule in oldFeatRules)
                bundleRepo.HardDeleteRule(rule);
            bundle.FeatureRules.Clear();

            foreach (var rule in request.FeatureRules)
            {
                bundle.FeatureRules.Add(
                    new BundleFeatureRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        FeatureName = rule.FeatureName,
                        Value = rule.Value,
                        IsActive = true,
                    }
                );
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>Handler for DeleteBundleCommand.</summary>
public sealed class DeleteBundleCommandHandler(
    IBundleRepository bundleRepo,
    IIdEncryptionService idEncryption,
    IEntitlementsUnitOfWork unitOfWork,
    ILocalizer l
) : ICommandHandler<DeleteBundleCommand>
{
    public async Task<Result> Handle(DeleteBundleCommand request, CancellationToken ct)
    {
        var id = idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                l["entity.invalidId", new { entity = l.Entity("bundle") }]
            );

        var bundle = await bundleRepo.GetByIdAsync(id, ct);

        if (bundle is null || bundle.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("bundle"));

        if (bundle.IsSystem)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                l["System bundles cannot be deleted."]
            );

        bundle.IsDeleted = true;
        bundle.DeletedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
