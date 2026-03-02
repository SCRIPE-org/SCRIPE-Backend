using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;

/// <summary>Handler for CreateEditionVersionCommand — snapshots current features.</summary>
public sealed class CreateEditionVersionCommandHandler
    : ICommandHandler<CreateEditionVersionCommand, string>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateEditionVersionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateEditionVersionCommand request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // Snapshot current feature values as JSON
        var featureSnapshot = edition
            .Features.Where(f => !f.IsDeleted)
            .ToDictionary(f => _idEncryption.Encrypt(f.FeatureId), f => f.Value);
        var snapshotJson = JsonSerializer.Serialize(featureSnapshot);

        // Determine next version number
        var nextVersion = edition.CurrentVersion + 1;

        var version = new EditionVersion
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            VersionNumber = nextVersion,
            ChangeNotes = request.ChangeNotes,
            RolloutStrategy = RolloutStrategy.Immediate,
            Status = RolloutStatus.Draft,
            FeatureValuesJson = snapshotJson,
            PublishedBy = _currentUser.Id,
        };

        // Add version directly via repository (edition is loaded AsNoTracking)
        await _editionRepo.AddVersionAsync(version, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(version.Id);
    }
}

/// <summary>Handler for PublishEditionVersionCommand — starts rollout.</summary>
public sealed class PublishEditionVersionCommandHandler
    : ICommandHandler<PublishEditionVersionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<PublishEditionVersionCommandHandler> _logger;

    public PublishEditionVersionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<PublishEditionVersionCommandHandler> logger
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(PublishEditionVersionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var versionId = _idEncryption.Decrypt(request.VersionId);
        if (editionId == Guid.Empty || versionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var version = edition.Versions.FirstOrDefault(v => v.Id == versionId && !v.IsDeleted);
        if (version == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition version"));

        if (version.Status != RolloutStatus.Draft)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only draft versions can be published."
            );

        // Parse rollout strategy
        if (
            !Enum.TryParse<RolloutStrategy>(
                request.RolloutStrategy,
                ignoreCase: true,
                out var strategy
            )
        )
            return Error.Validation(ErrorCodes.ValidationFailed, "Invalid rollout strategy.");

        version.RolloutStrategy = strategy;
        version.ScheduledAt = request.ScheduledAt;
        version.CanaryPercentage = request.CanaryPercentage;

        switch (strategy)
        {
            case RolloutStrategy.Immediate:
                // Apply immediately: restore features from snapshot
                await ApplyVersionToEditionAsync(edition, version, ct);
                version.Status = RolloutStatus.Completed;
                version.CompletedAt = DateTime.UtcNow;
                edition.CurrentVersion = version.VersionNumber;
                break;

            case RolloutStrategy.Scheduled:
                if (!request.ScheduledAt.HasValue)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Scheduled rollout requires a date."
                    );
                version.Status = RolloutStatus.Pending;
                break;

            case RolloutStrategy.AtRenewal:
                version.Status = RolloutStatus.Pending;
                break;

            case RolloutStrategy.Staged:
                if (
                    !request.CanaryPercentage.HasValue
                    || request.CanaryPercentage < 1
                    || request.CanaryPercentage > 99
                )
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Staged rollout requires a canary percentage (1-99)."
                    );
                version.Status = RolloutStatus.Rolling;
                break;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Edition version {VersionNumber} published for edition {EditionId} with strategy {Strategy}",
            version.VersionNumber,
            editionId,
            strategy
        );

        return Result.Success();
    }

    /// <summary>Apply a version's feature snapshot back to the edition's live features.</summary>
    private async Task ApplyVersionToEditionAsync(
        Edition edition,
        EditionVersion version,
        CancellationToken ct
    )
    {
        var snapshot =
            JsonSerializer.Deserialize<Dictionary<string, string>>(version.FeatureValuesJson)
            ?? new Dictionary<string, string>();

        foreach (var (encryptedFeatureId, value) in snapshot)
        {
            var featureId = _idEncryption.Decrypt(encryptedFeatureId);
            if (featureId == Guid.Empty)
                continue;

            await _editionRepo.UpsertFeatureValueAsync(edition.Id, featureId, value, ct);
        }
    }
}

/// <summary>Handler for CancelEditionVersionCommand.</summary>
public sealed class CancelEditionVersionCommandHandler
    : ICommandHandler<CancelEditionVersionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CancelEditionVersionCommandHandler(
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

    public async Task<Result> Handle(CancelEditionVersionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var versionId = _idEncryption.Decrypt(request.VersionId);
        if (editionId == Guid.Empty || versionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var version = edition.Versions.FirstOrDefault(v => v.Id == versionId && !v.IsDeleted);
        if (version == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition version"));

        if (version.Status == RolloutStatus.Completed)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot cancel a completed rollout."
            );

        if (version.Status == RolloutStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "This version is already canceled."
            );

        version.Status = RolloutStatus.Canceled;
        version.CanceledAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
