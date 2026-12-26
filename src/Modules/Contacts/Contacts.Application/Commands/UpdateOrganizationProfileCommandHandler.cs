using System;
using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateOrganizationProfileCommand
/// </summary>
public sealed class UpdateOrganizationProfileCommandHandler
    : IRequestHandler<UpdateOrganizationProfileCommand, Result>
{
    private readonly IOrganizationProfileRepository _repository;
    private readonly IContactRepository _partyRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateOrganizationProfileCommandHandler(
        IOrganizationProfileRepository repository,
        IContactRepository partyRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateOrganizationProfileCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("organizationProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationProfile"));
        }

        var party = await _partyRepository.GetByIdAsync(request.ContactId, ct);
        if (party == null || party.IsDeleted || party.TenantId != entity.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // Type invariant: OrganizationProfile is the Organization-side child table (see
        // CreateOrganizationProfileCommandHandler for the full rationale) -- also enforced here
        // since Update can reassign ContactId to a different party.
        if (party.Type != ContactType.Organization)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a party of type Organization can have a OrganizationProfile record."
            );
        }

        if (request.ContactId != entity.ContactId)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "An Organization profile cannot be reassigned to another Contact."
            );
        }

        if (!MatchesCurrentVersion(party.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed after it was read. Reload the profile and retry the update."
            );
        }

        // Pre-empt the DB's real unique index on ContactId (OrganizationProfileConfiguration.cs)
        // with a clean Conflict instead of an unhandled DbUpdateException at SaveChanges.
        // Excludes this entity's own id so re-saving the same ContactId isn't a false conflict.
        if (
            await _repository.ContactIdExistsAsync(
                request.ContactId,
                entity.TenantId ?? Guid.Empty,
                entity.Id,
                ct
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("organizationProfile")
            );
        }

        entity.LegalName = request.LegalName;
        entity.TaxId = request.TaxId;
        party.AdvanceRowVersion();

        var outcome = await _unitOfWork.SaveContactUpdateChangesAsync(ct);
        return outcome == ContactUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        requested is null || current is not null && current.AsSpan().SequenceEqual(requested);
}
