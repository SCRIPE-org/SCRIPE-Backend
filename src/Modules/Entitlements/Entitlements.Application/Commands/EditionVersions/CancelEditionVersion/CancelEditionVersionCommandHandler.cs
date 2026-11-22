using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;

/// <summary>Handler for CancelEditionVersionCommand.</summary>
/// <summary>
/// Represents the CancelEditionVersionCommandHandler type.
/// </summary>
public sealed class CancelEditionVersionCommandHandler
    : IRequestHandler<CancelEditionVersionCommand, Result>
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
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        var decryptedVersionId = _idEncryption.TryDecrypt(request.VersionId);
        if (
            decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
            || decryptedVersionId is null
            || decryptedVersionId == Guid.Empty
        )
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );
        var editionId = decryptedEditionId.Value;
        var versionId = decryptedVersionId.Value;

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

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
