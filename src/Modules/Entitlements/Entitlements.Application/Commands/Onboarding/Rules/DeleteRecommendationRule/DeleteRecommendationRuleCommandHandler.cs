using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Handler for soft-deleting a RecommendationRule.
/// </summary>
public sealed class DeleteRecommendationRuleCommandHandler
    : IRequestHandler<DeleteRecommendationRuleCommand, Result>
{
    private readonly IRecommendationRuleRepository _rulesRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteRecommendationRuleCommandHandler(
        IRecommendationRuleRepository rulesRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _rulesRepo = rulesRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteRecommendationRuleCommand request, CancellationToken ct)
    {
        // 1. Decrypt ID
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("recommendation rule") }]
            );
        }
        var id = decryptedId.Value;

        // 2. Load entity
        var entity = await _rulesRepo.GetByIdAsync(id, ct);
        if (entity is null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("recommendation rule"));
        }

        // 3. Protect system rules
        if (entity.IsSystem)
        {
            return Error.Validation("SystemProtected", "System rules cannot be deleted.");
        }

        // 4. Soft-delete
        entity.IsDeleted = true;
        entity.IsActive = false;
        _rulesRepo.Update(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
