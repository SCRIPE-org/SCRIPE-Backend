using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyRelationshipCommand
/// </summary>
public sealed class UpdatePartyRelationshipCommandHandler : IRequestHandler<UpdatePartyRelationshipCommand, Result>
{
    private readonly IPartyRelationshipRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdatePartyRelationshipCommandHandler(
        IPartyRelationshipRepository repository,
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

    public async Task<Result> Handle(UpdatePartyRelationshipCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyRelationship") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyRelationship"));
        }

        // Self-reference guard: a party can never have a relationship with itself.
        if (request.SourcePartyId == request.TargetPartyId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot have a relationship with itself.");
        }

        var sourceParty = await _partyRepository.GetByIdAsync(request.SourcePartyId, ct);
        if (sourceParty == null || sourceParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var targetParty = await _partyRepository.GetByIdAsync(request.TargetPartyId, ct);
        if (targetParty == null || targetParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        entity.SourcePartyId = request.SourcePartyId;
        entity.TargetPartyId = request.TargetPartyId;
        entity.RelationshipType = request.RelationshipType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}