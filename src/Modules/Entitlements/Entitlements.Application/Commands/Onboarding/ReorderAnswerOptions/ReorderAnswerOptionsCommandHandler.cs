using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

public sealed class ReorderAnswerOptionsCommandHandler
    : IRequestHandler<ReorderAnswerOptionsCommand, Result>
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public ReorderAnswerOptionsCommandHandler(
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(ReorderAnswerOptionsCommand request, CancellationToken ct)
    {
        for (var i = 0; i < request.OrderedOptionIds.Count; i++)
        {
            var optionId = _idEncryption.Decrypt(request.OrderedOptionIds[i]);
            if (optionId == Guid.Empty) continue;

            var option = await _optionRepo.GetByIdAsync(optionId, ct);
            if (option is null) continue;

            option.SortOrder = i;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
