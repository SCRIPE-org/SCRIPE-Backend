using System;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyPersonCommand
/// </summary>
public sealed class UpdatePartyPersonCommandHandler
    : IRequestHandler<UpdatePartyPersonCommand, Result>
{
    private readonly IPartyPersonRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdatePartyPersonCommandHandler(
        IPartyPersonRepository repository,
        IPartyRepository partyRepository,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdatePartyPersonCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyPerson") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyPerson"));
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
                "Only a party of type Person can have a PartyPerson record."
            );
        }

        if (request.PartyId != entity.PartyId)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "A Person profile cannot be reassigned to another Party."
            );
        }

        if (!MatchesCurrentVersion(party.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed after it was read. Reload the profile and retry the update."
            );
        }

        if (!string.IsNullOrWhiteSpace(entity.FullName))
        {
            // The legacy contract may still update demographic fields, but cannot silently
            // diverge the legacy structured names from the canonical FullName. Blank values
            // are treated as omitted here so older clients can update DOB/minor status for
            // profiles created without legacy FirstName/LastName values.
            if (
                (
                    !string.IsNullOrWhiteSpace(request.FirstName)
                    && request.FirstName != entity.FirstName
                )
                || (
                    !string.IsNullOrWhiteSpace(request.LastName)
                    && request.LastName != entity.LastName
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "Canonical Person names must be updated through PUT /api/v1/Parties/people/{partyId}."
                );
            }
        }
        else if (
            string.IsNullOrWhiteSpace(request.FirstName)
            || string.IsNullOrWhiteSpace(request.LastName)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "FirstName and LastName are required for a legacy Person profile."
            );
        }

        // Pre-empt the DB's real unique index on PartyId (PartyPersonConfiguration.cs) with a
        // clean Conflict instead of an unhandled DbUpdateException at SaveChanges. Excludes
        // this entity's own id so re-saving the same PartyId isn't a false conflict.
        if (
            await _repository.PartyIdExistsAsync(
                request.PartyId,
                entity.TenantId ?? Guid.Empty,
                entity.Id,
                ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("partyPerson"));
        }

        if (string.IsNullOrWhiteSpace(entity.FullName))
        {
            entity.FirstName = request.FirstName;
            entity.LastName = request.LastName;
        }
        entity.DateOfBirth = request.DateOfBirth;
        entity.IsMinor = request.IsMinor;
        party.AdvanceRowVersion();

        var outcome = await _unitOfWork.SavePartyUpdateChangesAsync(ct);
        return outcome == PartyUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        requested is null || current is not null && current.AsSpan().SequenceEqual(requested);
}
