using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyPersonCommand
/// </summary>
public sealed class UpdatePartyPersonCommandHandler : IRequestHandler<UpdatePartyPersonCommand, Result>
{
    private readonly IPartyPersonRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdatePartyPersonCommandHandler(
        IPartyPersonRepository repository,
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

    public async Task<Result> Handle(UpdatePartyPersonCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyPerson") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyPerson"));
        }

        // ADR-002: a subtype belongs to exactly one Party for its lifetime.
        // Re-parenting it would silently change the person's canonical identity.
        if (request.PartyId != entity.PartyId)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "A PartyPerson cannot be reassigned to another Party.");
        }

        var party = await _partyRepository.GetByIdAsync(request.PartyId, ct);
        if (party == null || party.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // Type invariant: PartyPerson is the Person-side child table (see
        // CreatePartyPersonCommandHandler for the full rationale) -- also enforced here since
        // Update can reassign PartyId to a different party.
        if (party.Type != PartyType.Person)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a party of type Person can have a PartyPerson record.");
        }

        // Pre-empt the DB's real unique index on PartyId (PartyPersonConfiguration.cs) with a
        // clean Conflict instead of an unhandled DbUpdateException at SaveChanges. Excludes
        // this entity's own id so re-saving the same PartyId isn't a false conflict.
        if (await _repository.PartyIdExistsAsync(request.PartyId, entity.Id, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("partyPerson"));
        }

        entity.FirstName = request.FirstName;
        entity.LastName = request.LastName;
        entity.DateOfBirth = request.DateOfBirth;
        entity.IsMinor = request.IsMinor;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}