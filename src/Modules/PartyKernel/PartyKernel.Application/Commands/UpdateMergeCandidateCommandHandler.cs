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
    private readonly IPartyRepository _partyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
        IPartyRepository partyRepository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMergeCandidateCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("mergeCandidate") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("mergeCandidate"));
        }

        // Self-reference guard: a party can never be recorded as its own merge duplicate.
        if (request.PrimaryPartyId == request.DuplicatePartyId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot be recorded as its own merge duplicate.");
        }

        var primaryParty = await _partyRepository.GetByIdAsync(request.PrimaryPartyId, ct);
        if (primaryParty == null || primaryParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var duplicateParty = await _partyRepository.GetByIdAsync(request.DuplicatePartyId, ct);
        if (duplicateParty == null || duplicateParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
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