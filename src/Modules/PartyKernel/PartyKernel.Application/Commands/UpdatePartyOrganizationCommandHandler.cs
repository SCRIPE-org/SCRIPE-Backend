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
/// Handler for UpdatePartyOrganizationCommand
/// </summary>
public sealed class UpdatePartyOrganizationCommandHandler
    : IRequestHandler<UpdatePartyOrganizationCommand, Result>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdatePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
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

    public async Task<Result> Handle(UpdatePartyOrganizationCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyOrganization") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyOrganization"));
        }

        var party = await _partyRepository.GetByIdAsync(request.PartyId, ct);
        if (party == null || party.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // Type invariant: PartyOrganization is the Organization-side child table (see
        // CreatePartyOrganizationCommandHandler for the full rationale) -- also enforced here
        // since Update can reassign PartyId to a different party.
        if (party.Type != PartyType.Organization)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a party of type Organization can have a PartyOrganization record."
            );
        }

        if (request.PartyId != entity.PartyId)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "An Organization profile cannot be reassigned to another Party."
            );
        }

        if (!MatchesCurrentVersion(party.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed after it was read. Reload the profile and retry the update."
            );
        }

        // Pre-empt the DB's real unique index on PartyId (PartyOrganizationConfiguration.cs)
        // with a clean Conflict instead of an unhandled DbUpdateException at SaveChanges.
        // Excludes this entity's own id so re-saving the same PartyId isn't a false conflict.
        if (
            await _repository.PartyIdExistsAsync(
                request.PartyId,
                entity.TenantId ?? Guid.Empty,
                entity.Id,
                ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("partyOrganization"));
        }

        entity.LegalName = request.LegalName;
        entity.TaxId = request.TaxId;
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
