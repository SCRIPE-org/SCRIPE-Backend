using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.DeleteEdition;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Editions.DeleteEdition;

/// <summary>Handler for DeleteEditionCommand.</summary>
/// <summary>
/// Represents the DeleteEditionCommandHandler type.
/// </summary>
public sealed class DeleteEditionCommandHandler : IRequestHandler<DeleteEditionCommand, Result>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;

    public DeleteEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result> Handle(DeleteEditionCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );
        var id = decryptedId.Value;

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        // B3: Block deletion if there are active subscriptions on this edition
        var activeSubs = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(id, ct);
        if (activeSubs.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Cannot delete this edition — {activeSubs.Count} active subscription(s) are still using it. Cancel or migrate them first."
            );

        // Check if this edition is referenced as a fallback by another edition
        var isReferencedAsFallback = await _editionRepo.ExistsAsync(
            e => e.FallbackEditionId == id && !e.IsDeleted,
            ct
        );
        if (isReferencedAsFallback)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot delete this edition — it is referenced as a fallback plan by another edition. Remove the fallback reference first."
            );

        edition.IsDeleted = true;
        edition.DeletedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
