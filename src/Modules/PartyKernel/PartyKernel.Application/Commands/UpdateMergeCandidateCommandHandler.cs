using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdateMergeCandidateCommand
/// </summary>
public sealed class UpdateMergeCandidateCommandHandler : IRequestHandler<UpdateMergeCandidateCommand, Result>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMergeCandidateCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("mergeCandidate") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("mergeCandidate"));
        }

        entity.PrimaryPartyId = request.PrimaryPartyId;
        entity.DuplicatePartyId = request.DuplicatePartyId;
        entity.Status = request.Status;
        entity.MatchScore = request.MatchScore;
        entity.Reason = request.Reason;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}