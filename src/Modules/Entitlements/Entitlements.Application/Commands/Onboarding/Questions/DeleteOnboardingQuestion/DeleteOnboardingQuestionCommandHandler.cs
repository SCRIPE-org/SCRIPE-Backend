using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;

/// <summary>
/// Handler for soft-deleting an OnboardingQuestion.
/// </summary>
public sealed class DeleteOnboardingQuestionCommandHandler
    : IRequestHandler<DeleteOnboardingQuestionCommand, Result>
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteOnboardingQuestionCommandHandler(
        IOnboardingQuestionRepository questionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _questionRepo = questionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteOnboardingQuestionCommand request, CancellationToken ct)
    {
        // 1. Decrypt ID
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("onboarding question") }]
            );
        }
        var id = decryptedId.Value;

        // 2. Load entity
        var entity = await _questionRepo.GetByIdAsync(id, ct);
        if (entity is null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("onboarding question"));
        }

        // 3. Protect system questions
        if (entity.IsSystem)
        {
            return Error.Validation("SystemProtected", "System questions cannot be deleted.");
        }

        // 4. Soft-delete
        entity.IsDeleted = true;
        entity.IsActive = false;
        _questionRepo.Update(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
